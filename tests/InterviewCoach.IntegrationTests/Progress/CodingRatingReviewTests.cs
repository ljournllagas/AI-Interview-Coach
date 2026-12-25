using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.Coding;
using InterviewCoach.IntegrationTests.Drills;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.Progress;

/// <summary>Self-ratings on passed Coding Lab runs: rating, Today's review, results and Learning activity (D-152).</summary>
[Collection("api-progress")]
public sealed class CodingRatingReviewTests(ApiFactory factory) : IAsyncLifetime
{
    private const string Challenge = "distinct-in-order";
    private const string ItemKey = "dotnet-backend-engineer:distinct-in-order";
    private const string RatedNeedsPractice = "You passed the tests and rated this Needs practice.";
    private const string RatedGotIt = "You passed the tests and rated this Got it.";

    private static readonly DateTimeOffset Base = new(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await CleanupAsync();

    public async ValueTask DisposeAsync() => await CleanupAsync();

    [Fact]
    public async Task Rating_a_passed_attempt_schedules_it_and_a_second_choice_overwrites()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var (client, token, userId) = await SignInAsync(host, "coding-rate");
        var attemptId = await SeedAsync(userId, Challenge, "passed", Base.AddHours(-1));
        Assert.Equal(0, (await ReviewAsync(client)).GetProperty("totalCount").GetInt32());

        var rated = await RateOkAsync(client, token, attemptId, "needs-practice");

        Assert.Equal(["id", "nextReviewAt", "ratedAt", "rating"], rated.EnumerateObject().Select(p => p.Name).Order(StringComparer.OrdinalIgnoreCase));
        Assert.Equal(attemptId, rated.GetProperty("id").GetGuid());
        Assert.Equal("needs-practice", rated.GetProperty("rating").GetString());
        Assert.Equal(Base, rated.GetProperty("ratedAt").GetDateTimeOffset());
        var tomorrow = ReviewQueueRules.LadderDueAt(Base, 0);
        Assert.Equal(tomorrow, rated.GetProperty("nextReviewAt").GetDateTimeOffset());
        Assert.Equal(0, (await ReviewAsync(client)).GetProperty("totalCount").GetInt32());
        clock.Now = tomorrow;
        var item = Assert.Single((await ReviewAsync(client)).GetProperty("items").EnumerateArray());
        Assert.Equal(ItemKey, item.GetProperty("itemKey").GetString());
        Assert.Equal(RatedNeedsPractice, item.GetProperty("description").GetString());
        Assert.Equal(Base.AddHours(-1), item.GetProperty("dueAt").GetDateTimeOffset());
        var view = await GetAsync(client, $"/api/v1/coding-attempts/{attemptId}");
        Assert.Equal("needs-practice", view.GetProperty("rating").GetString());
        Assert.Equal(Base, view.GetProperty("ratedAt").GetDateTimeOffset());
        var history = Assert.Single((await GetAsync(client, $"/api/v1/coding-attempts/history?challengeKey={Challenge}")).EnumerateArray());
        Assert.Equal("needs-practice", history.GetProperty("rating").GetString());
        Assert.Equal(Base, history.GetProperty("ratedAt").GetDateTimeOffset());

        // Due (needs practice), so "Got it" climbs one step: 0 -> 1.
        clock.Now = tomorrow.AddMinutes(1);
        var gotIt = await RateOkAsync(client, token, attemptId, "got-it");
        Assert.Equal(ReviewQueueRules.LadderDueAt(clock.Now, 1), gotIt.GetProperty("nextReviewAt").GetDateTimeOffset());
        Assert.Equal(clock.Now, gotIt.GetProperty("ratedAt").GetDateTimeOffset());
        Assert.Equal(0, (await ReviewAsync(client)).GetProperty("totalCount").GetInt32());

        // Not yet due: same step, counted from today.
        clock.Now = tomorrow.AddDays(1);
        var again = await RateOkAsync(client, token, attemptId, "got-it");
        Assert.Equal(ReviewQueueRules.LadderDueAt(clock.Now, 1), again.GetProperty("nextReviewAt").GetDateTimeOffset());
        var completion = await CompletionAsync(userId);
        Assert.Equal(1, completion.Step);
        Assert.Equal(clock.Now, completion.CompletedAt);

        clock.Now = completion.NextReviewAt;
        var due = Assert.Single((await ReviewAsync(client)).GetProperty("items").EnumerateArray());
        Assert.Equal(RatedGotIt, due.GetProperty("description").GetString());
    }

    [Fact]
    public async Task Review_actions_on_a_passed_rated_item_keep_its_step()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var (client, token, userId) = await SignInAsync(host, "coding-rated-actions");
        var attemptId = await SeedAsync(userId, Challenge, "passed", Base.AddHours(-1));
        await RateOkAsync(client, token, attemptId, "got-it");

        clock.Now = ReviewQueueRules.LadderDueAt(Base, 1);
        var skipped = await ReviewActionAsync(client, token, new { source = "coding_attempt", itemKey = ItemKey, outcome = "skip" });
        Assert.Equal(HttpStatusCode.OK, skipped.StatusCode);
        var skippedBody = await ApiClient.ReadJson(skipped);
        Assert.Equal(1, skippedBody.GetProperty("step").GetInt32());
        Assert.Equal(ReviewQueueRules.SkipUntil(clock.Now), skippedBody.GetProperty("nextReviewAt").GetDateTimeOffset());
        Assert.Equal(0, (await ReviewAsync(client)).GetProperty("totalCount").GetInt32());

        clock.Now = ReviewQueueRules.SkipUntil(clock.Now);
        Assert.Equal(1, (await ReviewAsync(client)).GetProperty("totalCount").GetInt32());
        var plain = await ReviewActionAsync(client, token, new { source = "coding_attempt", itemKey = ItemKey });
        Assert.Equal(HttpStatusCode.OK, plain.StatusCode);
        Assert.Equal(1, (await ApiClient.ReadJson(plain)).GetProperty("step").GetInt32());

        var rating = await ReviewActionAsync(client, token, new { source = "coding_attempt", itemKey = ItemKey, rating = "got-it" });
        Assert.Equal(HttpStatusCode.BadRequest, rating.StatusCode);
    }

    [Fact]
    public async Task A_newer_attempt_decides_the_item()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var (client, token, userId) = await SignInAsync(host, "coding-newer");
        var first = await SeedAsync(userId, Challenge, "passed", Base.AddHours(-2));
        await RateOkAsync(client, token, first, "needs-practice");

        // A newer passing run that is not rated yet: not due.
        await SeedAsync(userId, Challenge, "passed", Base.AddMinutes(1));
        clock.Now = Base.AddMinutes(2);
        Assert.Equal(0, (await ReviewAsync(client)).GetProperty("totalCount").GetInt32());
        var complete = await ReviewActionAsync(client, token, new { source = "coding_attempt", itemKey = ItemKey });
        Assert.Equal(HttpStatusCode.NotFound, complete.StatusCode);

        // A newer failing run: the failed rule, unchanged.
        await SeedAsync(userId, Challenge, "failed", Base.AddMinutes(3));
        clock.Now = Base.AddMinutes(4);
        var item = Assert.Single((await ReviewAsync(client)).GetProperty("items").EnumerateArray());
        Assert.Equal("Latest attempt passed 1 of 5 tests.", item.GetProperty("description").GetString());
    }

    [Fact]
    public async Task Rating_rejects_bad_values_other_users_old_attempts_and_failed_runs()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var (client, token, userId) = await SignInAsync(host, "coding-reject");
        var (otherClient, otherToken, _) = await SignInAsync(host, "coding-reject-other");
        var older = await SeedAsync(userId, Challenge, "passed", Base.AddHours(-2));
        var latest = await SeedAsync(userId, Challenge, "passed", Base.AddHours(-1));
        var failed = await SeedAsync(userId, "chunk-by-size", "failed", Base.AddHours(-1));

        foreach (var body in new object[] { new { rating = "solid" }, new { rating = "" }, new { } })
        {
            var response = await RateAsync(client, token, latest, body);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.True((await ApiClient.ReadJson(response)).GetProperty("errors").TryGetProperty("rating", out _));
        }

        var gotIt = new { rating = "got-it" };
        Assert.Equal(HttpStatusCode.NotFound, (await RateAsync(client, token, Guid.NewGuid(), gotIt)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await RateAsync(otherClient, otherToken, latest, gotIt)).StatusCode);
        foreach (var id in new[] { older, failed })
        {
            var response = await RateAsync(client, token, id, gotIt);
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("CODING_ATTEMPT_NOT_RATABLE", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        }

        using var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/coding-attempts/results", Ct)).StatusCode);

        await using var db = factory.CreateDbContextForUser(userId);
        using var scope = ApiFactory.UserScope(userId);
        Assert.False(await db.CodingAttempts.AnyAsync(row => row.Rating != null, Ct));
        Assert.False(await db.ReviewCompletions.AnyAsync(Ct));
    }

    [Fact]
    public async Task Results_report_the_latest_attempt_per_challenge_and_competency_for_the_caller_only()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var (client, token, userId) = await SignInAsync(host, "coding-results");
        var (otherClient, _, otherId) = await SignInAsync(host, "coding-results-other");

        await SeedAsync(userId, Challenge, "failed", Base.AddHours(-5));
        var rated = await SeedAsync(userId, Challenge, "passed", Base.AddHours(-4));
        await RateOkAsync(client, token, rated, "needs-practice");
        await SeedAsync(userId, "chunk-by-size", "passed", Base.AddHours(-3));
        await SeedAsync(userId, "top-k-tokens", "failed", Base.AddHours(-2));
        await SeedAsync(userId, "retired-challenge", "failed", Base.AddHours(-1));
        await SeedAsync(otherId, "merge-intervals", "failed", Base.AddHours(-1));

        var rows = (await GetAsync(client, "/api/v1/coding-attempts/results")).EnumerateArray()
            .Select(row => (
                Profile: row.GetProperty("profileKey").GetString(),
                Challenge: row.GetProperty("challengeKey").GetString(),
                Competency: row.GetProperty("competencyKey").GetString(),
                Rating: row.GetProperty("rating").GetString(),
                UpdatedAt: row.GetProperty("updatedAt").GetDateTimeOffset()))
            .ToArray();

        (string, string, string)[] keys =
        [
            .. new[] { "top-k-tokens", "chunk-by-size", Challenge }
                .Select(key => CodingChallengeCatalog.Find(key)!.Challenge)
                .SelectMany(challenge => challenge.CompetencyKeys.Select(
                    competency => (challenge.CareerProfileKey, challenge.Key, competency))),
        ];
        Assert.Equal(keys, rows.Select(row => (row.Profile!, row.Challenge!, row.Competency!)));
        Assert.All(rows.Where(row => row.Challenge == "top-k-tokens"), row =>
            Assert.Equal(("needs-practice", Base.AddHours(-2)), (row.Rating, row.UpdatedAt)));
        // Passed but not rated counts as got-it at the run time.
        Assert.All(rows.Where(row => row.Challenge == "chunk-by-size"), row =>
            Assert.Equal(("got-it", Base.AddHours(-3)), (row.Rating, row.UpdatedAt)));
        Assert.All(rows.Where(row => row.Challenge == Challenge), row =>
            Assert.Equal(("needs-practice", Base), (row.Rating, row.UpdatedAt)));

        var otherRows = (await GetAsync(otherClient, "/api/v1/coding-attempts/results")).EnumerateArray();
        Assert.All(otherRows, row => Assert.Equal("merge-intervals", row.GetProperty("challengeKey").GetString()));
    }

    [Fact]
    public async Task A_rating_does_not_count_as_a_second_learning_activity()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var (client, token, userId) = await SignInAsync(host, "coding-activity");
        var attemptId = await SeedAsync(userId, Challenge, "passed", Base.AddHours(-1));
        await RateOkAsync(client, token, attemptId, "needs-practice");

        var activity = await GetAsync(client, "/api/v1/progress/activity");

        Assert.Equal(0, activity.GetProperty("counts").GetProperty("reviews").GetInt32());
        Assert.Equal(1, activity.GetProperty("counts").GetProperty("codingAttempts").GetInt32());
        Assert.Equal(1, activity.GetProperty("counts").GetProperty("total").GetInt32());
        var only = Assert.Single(activity.GetProperty("timeline").EnumerateArray());
        Assert.Equal("coding_attempt", only.GetProperty("type").GetString());

        // A review action on the same item is still a review.
        clock.Now = ReviewQueueRules.LadderDueAt(Base, 0);
        var skipped = await ReviewActionAsync(client, token, new { source = "coding_attempt", itemKey = ItemKey, outcome = "skip" });
        Assert.Equal(HttpStatusCode.OK, skipped.StatusCode);
        var after = await GetAsync(client, "/api/v1/progress/activity");
        Assert.Equal(1, after.GetProperty("counts").GetProperty("reviews").GetInt32());
        Assert.Contains(
            after.GetProperty("timeline").EnumerateArray(),
            row => row.GetProperty("type").GetString() == "review_completed");
    }

    private WebApplicationFactory<Program> HostWithClock(TimeProvider clock) =>
        factory.WithConfig().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton(clock)));

    private async Task<(HttpClient Client, string Token, Guid UserId)> SignInAsync(
        WebApplicationFactory<Program> host,
        string prefix)
    {
        var email = $"{prefix}-{Guid.NewGuid():N}@example.test";
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        await using var db = factory.CreateDbContext();
        var userId = await db.Users.Where(row => row.Email == email).Select(row => row.Id).SingleAsync(Ct);
        return (client, token, userId);
    }

    private async Task<Guid> SeedAsync(Guid userId, string challengeKey, string status, DateTimeOffset createdAt)
    {
        var id = Guid.NewGuid();
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        db.CodingAttempts.Add(new CodingAttempt
        {
            Id = id,
            ChallengeKey = challengeKey,
            Language = "csharp",
            CareerProfileKey = CodingChallengeCatalog.Find(challengeKey)?.Challenge.CareerProfileKey
                ?? "dotnet-backend-engineer",
            Code = "code",
            Status = status,
            PassedTests = status == "passed" ? 5 : 1,
            TotalTests = 5,
            Result = "{}",
            CreatedAt = createdAt,
        });
        await db.SaveChangesAsync(Ct);
        return id;
    }

    private async Task<(int Step, DateTimeOffset CompletedAt, DateTimeOffset NextReviewAt)> CompletionAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        var row = await db.ReviewCompletions.SingleAsync(Ct);
        return (row.Step, row.CompletedAt, row.NextReviewAt);
    }

    private static Task<HttpResponseMessage> RateAsync(HttpClient client, string token, Guid attemptId, object body) =>
        ApiClient.SendAsync(client, HttpMethod.Put, $"/api/v1/coding-attempts/{attemptId}/rating", token, body);

    private static async Task<JsonElement> RateOkAsync(HttpClient client, string token, Guid attemptId, string rating)
    {
        var response = await RateAsync(client, token, attemptId, new { rating });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static Task<HttpResponseMessage> ReviewActionAsync(HttpClient client, string token, object body) =>
        ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/review/complete", token, body);

    private static async Task<JsonElement> GetAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static Task<JsonElement> ReviewAsync(HttpClient client) => GetAsync(client, "/api/v1/review");

    private async Task CleanupAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"""
            DELETE FROM review_completions;
            DELETE FROM coding_attempts;
            """,
            Ct);
    }
}
