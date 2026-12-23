using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.Coding;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Drills;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.Progress;

[Collection("api")]
public sealed class WeakEvidenceReviewTests(ApiFactory factory) : IAsyncLifetime
{
    private const string CodingKey = "dotnet-backend-engineer:distinct-in-order";

    private static readonly DateTimeOffset Base = new(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await CleanupAsync(db);
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = factory.CreateDbContext();
        await CleanupAsync(db);
    }

    [Fact]
    public async Task Coding_failing_latest_attempt_is_due_with_fields()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-coding-fields");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        await SeedCodingAttemptAsync(userId, "distinct-in-order", "failed", 2, 5, Base);

        var queue = await GetReviewAsync(client);
        Assert.Equal(1, queue.GetProperty("totalCount").GetInt32());
        var counts = queue.GetProperty("counts");
        Assert.Equal(1, counts.GetProperty("codingAttempt").GetInt32());
        Assert.Equal(0, counts.GetProperty("practiceDrill").GetInt32());
        Assert.Equal(1, counts.GetProperty("total").GetInt32());
        var item = Assert.Single(queue.GetProperty("items").EnumerateArray());
        Assert.Equal("coding_attempt", item.GetProperty("source").GetString());
        Assert.Equal(CodingKey, item.GetProperty("itemKey").GetString());
        Assert.Equal("dotnet-backend-engineer", item.GetProperty("profileKey").GetString());
        Assert.Equal(".NET Backend Engineer", item.GetProperty("profileDisplayName").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("competencyKey").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("competencyDisplayName").ValueKind);
        Assert.Equal("Distinct values in order", item.GetProperty("title").GetString());
        Assert.Equal("Latest attempt passed 2 of 5 tests.", item.GetProperty("description").GetString());
        Assert.Equal(Base, item.GetProperty("dueAt").GetDateTimeOffset());
        Assert.Equal("distinct-in-order", item.GetProperty("codingChallengeKey").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("drillId").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("practiceDrillId").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("practiceDrillSourceInterviewId").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("practiceDrillSourceJobDescriptionId").ValueKind);
    }

    [Fact]
    public async Task Coding_zero_total_tests_description()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-coding-zero");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        await SeedCodingAttemptAsync(userId, "distinct-in-order", "compile_error", 0, 0, Base);

        var queue = await GetReviewAsync(client);
        var item = Assert.Single(queue.GetProperty("items").EnumerateArray());
        Assert.Equal("Latest attempt did not run its tests.", item.GetProperty("description").GetString());
    }

    [Fact]
    public async Task Coding_each_non_passed_status_is_due()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-coding-statuses");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        await SeedCodingAttemptAsync(userId, "distinct-in-order", "failed", 2, 5, Base);
        await SeedCodingAttemptAsync(userId, "chunk-by-size", "compile_error", 0, 0, Base);
        await SeedCodingAttemptAsync(userId, "top-k-tokens", "runtime_error", 3, 4, Base);
        await SeedCodingAttemptAsync(userId, "merge-intervals", "timeout", 1, 3, Base);

        var queue = await GetReviewAsync(client);
        Assert.Equal(4, queue.GetProperty("totalCount").GetInt32());
        var items = queue.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(4, items.Count);
        Assert.All(items, item => Assert.Equal("coding_attempt", item.GetProperty("source").GetString()));
        Assert.Equal(
            [
                "ai-engineer:merge-intervals",
                "ai-engineer:top-k-tokens",
                "dotnet-backend-engineer:chunk-by-size",
                "dotnet-backend-engineer:distinct-in-order",
            ],
            items.Select(item => item.GetProperty("itemKey").GetString()!).Order(StringComparer.Ordinal).ToList());
    }

    [Fact]
    public async Task Coding_later_pass_clears_item()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-coding-pass");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        await SeedCodingAttemptAsync(userId, "distinct-in-order", "failed", 2, 5, Base);
        await SeedCodingAttemptAsync(userId, "distinct-in-order", "passed", 4, 4, Base.AddMinutes(1));
        await SeedCodingAttemptAsync(userId, "retry-delays", "passed", 4, 4, Base);
        await SeedCodingAttemptAsync(userId, "retry-delays", "failed", 3, 4, Base.AddMinutes(1));

        var queue = await GetReviewAsync(client);
        var item = Assert.Single(queue.GetProperty("items").EnumerateArray());
        Assert.Equal("dotnet-backend-engineer:retry-delays", item.GetProperty("itemKey").GetString());
        Assert.Equal("retry-delays", item.GetProperty("codingChallengeKey").GetString());
        Assert.Equal("Latest attempt passed 3 of 4 tests.", item.GetProperty("description").GetString());
    }

    [Fact]
    public async Task Coding_stale_challenge_and_profile_mismatch_are_skipped()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-coding-stale");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        await SeedCodingAttemptAsync(
            userId,
            "removed-challenge",
            "failed",
            1,
            2,
            Base,
            profileKey: "dotnet-backend-engineer");
        await SeedCodingAttemptAsync(
            userId,
            "distinct-in-order",
            "failed",
            1,
            5,
            Base,
            profileKey: "other");

        var queue = await GetReviewAsync(client);
        Assert.Equal(0, queue.GetProperty("totalCount").GetInt32());
        Assert.Empty(queue.GetProperty("items").EnumerateArray());
        Assert.Equal(0, queue.GetProperty("counts").GetProperty("codingAttempt").GetInt32());
    }

    [Fact]
    public async Task Coding_completion_suppresses_for_two_days_and_new_failure_redue()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-coding-suppress");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        await SeedCodingAttemptAsync(userId, "distinct-in-order", "failed", 2, 5, Base);

        var first = await CompleteAsync(client, token, "coding_attempt", CodingKey);
        Assert.Equal("coding_attempt", first.GetProperty("source").GetString());
        Assert.Equal(CodingKey, first.GetProperty("itemKey").GetString());
        Assert.Equal(Base, first.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(
            Base + ReviewQueueRules.WeakReviewInterval,
            first.GetProperty("nextReviewAt").GetDateTimeOffset());

        clock.Now = Base.AddHours(1);
        var second = await CompleteAsync(client, token, "coding_attempt", CodingKey);
        Assert.Equal(Base, second.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(
            Base + ReviewQueueRules.WeakReviewInterval,
            second.GetProperty("nextReviewAt").GetDateTimeOffset());

        clock.Now = Base.AddDays(1);
        var hidden = await GetReviewAsync(client);
        Assert.Equal(0, hidden.GetProperty("totalCount").GetInt32());
        Assert.Empty(hidden.GetProperty("items").EnumerateArray());

        clock.Now = Base + ReviewQueueRules.WeakReviewInterval;
        var dueAgain = await GetReviewAsync(client);
        Assert.Equal(1, dueAgain.GetProperty("totalCount").GetInt32());
        Assert.Single(dueAgain.GetProperty("items").EnumerateArray());

        var third = await CompleteAsync(client, token, "coding_attempt", CodingKey);
        Assert.Equal(Base.AddDays(2), third.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddDays(4), third.GetProperty("nextReviewAt").GetDateTimeOffset());

        clock.Now = Base.AddDays(2).AddMinutes(1);
        await SeedCodingAttemptAsync(userId, "distinct-in-order", "failed", 3, 5, clock.Now);

        var afterNewFailure = await GetReviewAsync(client);
        var item = Assert.Single(afterNewFailure.GetProperty("items").EnumerateArray());
        Assert.Equal(clock.Now, item.GetProperty("dueAt").GetDateTimeOffset());
        Assert.Equal("Latest attempt passed 3 of 5 tests.", item.GetProperty("description").GetString());
    }

    [Fact]
    public async Task Coding_completion_404s_and_400()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var emailA = UniqueEmail("weak-coding-complete-a");
        var emailB = UniqueEmail("weak-coding-complete-b");
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: emailA);
        await ApiClient.SignedInAsync(host, email: emailB);
        var userIdA = await UserIdAsync(emailA);
        var userIdB = await UserIdAsync(emailB);
        await SeedCodingAttemptAsync(userIdA, "distinct-in-order", "passed", 4, 4, Base);
        await SeedCodingAttemptAsync(
            userIdA,
            "retry-delays",
            "failed",
            1,
            4,
            Base,
            profileKey: "ai-engineer");
        await SeedCodingAttemptAsync(userIdB, "merge-intervals", "failed", 1, 4, Base);

        var invalid = await ApiClient.SendAsync(
            clientA,
            HttpMethod.Post,
            "/api/v1/review/complete",
            tokenA,
            new { source = "coding_attempt", itemKey = "dotnet" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var invalidBody = await ApiClient.ReadJson(invalid);
        Assert.Equal(
            "Choose a review item.",
            invalidBody.GetProperty("errors").GetProperty("itemKey").EnumerateArray().Single().GetString());

        await AssertNotFoundAsync(clientA, tokenA, "coding_attempt", "dotnet-backend-engineer:removed-challenge");
        await AssertNotFoundAsync(clientA, tokenA, "coding_attempt", "ai-engineer:retry-delays");
        await AssertNotFoundAsync(clientA, tokenA, "coding_attempt", "dotnet-backend-engineer:chunk-by-size");
        await AssertNotFoundAsync(clientA, tokenA, "coding_attempt", CodingKey);
        await AssertNotFoundAsync(clientA, tokenA, "coding_attempt", "ai-engineer:merge-intervals");
    }

    [Fact]
    public async Task Coding_completion_does_not_change_attempts()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-coding-snapshot");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        await SeedCodingAttemptAsync(userId, "distinct-in-order", "failed", 2, 5, Base);

        var before = await WithUserDbAsync(userId, async db =>
            await db.CodingAttempts
                .AsNoTracking()
                .OrderBy(row => row.Id)
                .Select(row => new CodingAttemptSnapshot(
                    row.UserId,
                    row.Id,
                    row.ChallengeKey,
                    row.Language,
                    row.CareerProfileKey,
                    row.Code,
                    row.Status,
                    row.PassedTests,
                    row.TotalTests,
                    row.Result,
                    row.Feedback,
                    row.FeedbackPromptVersion,
                    row.FeedbackModelId,
                    row.FeedbackAt,
                    row.CreatedAt))
                .ToListAsync(Ct));

        await CompleteAsync(client, token, "coding_attempt", CodingKey);

        var after = await WithUserDbAsync(userId, async db =>
            await db.CodingAttempts
                .AsNoTracking()
                .OrderBy(row => row.Id)
                .Select(row => new CodingAttemptSnapshot(
                    row.UserId,
                    row.Id,
                    row.ChallengeKey,
                    row.Language,
                    row.CareerProfileKey,
                    row.Code,
                    row.Status,
                    row.PassedTests,
                    row.TotalTests,
                    row.Result,
                    row.Feedback,
                    row.FeedbackPromptVersion,
                    row.FeedbackModelId,
                    row.FeedbackAt,
                    row.CreatedAt))
                .ToListAsync(Ct));

        Assert.Equal(before, after);
        Assert.Single(before);
        await WithUserDbAsync(userId, async db =>
        {
            var completion = await db.ReviewCompletions.SingleAsync(Ct);
            Assert.Equal("coding_attempt", completion.Source);
            Assert.Equal(CodingKey, completion.ItemKey);
            return true;
        });
    }

    [Fact]
    public async Task Coding_other_user_attempts_never_appear()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var emailA = UniqueEmail("weak-coding-other-a");
        var emailB = UniqueEmail("weak-coding-other-b");
        var (clientA, _) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, _) = await ApiClient.SignedInAsync(host, email: emailB);
        var userIdA = await UserIdAsync(emailA);
        var userIdB = await UserIdAsync(emailB);
        await SeedCodingAttemptAsync(userIdA, "chunk-by-size", "failed", 1, 4, Base);
        await SeedCodingAttemptAsync(userIdB, "distinct-in-order", "failed", 2, 5, Base);

        var queueA = await GetReviewAsync(clientA);
        var itemA = Assert.Single(queueA.GetProperty("items").EnumerateArray());
        Assert.Equal("dotnet-backend-engineer:chunk-by-size", itemA.GetProperty("itemKey").GetString());

        var queueB = await GetReviewAsync(clientB);
        var itemB = Assert.Single(queueB.GetProperty("items").EnumerateArray());
        Assert.Equal(CodingKey, itemB.GetProperty("itemKey").GetString());
    }

    private static async Task CleanupAsync(AppDbContext db)
    {
        await db.Database.ExecuteSqlAsync(
            $"""
            DELETE FROM review_completions;
            DELETE FROM study_explain_back_attempts;
            DELETE FROM glossary_term_progress;
            DELETE FROM prep_bank_progress;
            DELETE FROM practice_drills;
            DELETE FROM prep_briefs;
            DELETE FROM coding_attempts;
            DELETE FROM interview_turn_hints;
            DELETE FROM interview_turns;
            DELETE FROM interviews;
            DELETE FROM job_descriptions;
            """,
            Ct);
    }

    private WebApplicationFactory<Program> HostWithClock(TimeProvider clock) =>
        factory.WithConfig().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton(clock)));

    private async Task<Guid> UserIdAsync(string email)
    {
        await using var db = factory.CreateDbContext();
        return await db.Users
            .Where(row => row.Email == email)
            .Select(row => row.Id)
            .SingleAsync(Ct);
    }

    private async Task<T> WithUserDbAsync<T>(Guid userId, Func<AppDbContext, Task<T>> action)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        return await action(db);
    }

    private async Task ExecuteUserDbAsync(Guid userId, Func<AppDbContext, Task> action) =>
        await WithUserDbAsync(userId, async db =>
        {
            await action(db);
            return true;
        });

    private async Task SeedCodingAttemptAsync(
        Guid userId,
        string challengeKey,
        string status,
        int passed,
        int total,
        DateTimeOffset createdAt,
        string? profileKey = null)
    {
        var effectiveProfileKey = profileKey
            ?? CodingChallengeCatalog.Find(challengeKey)?.Challenge.CareerProfileKey
            ?? "dotnet-backend-engineer";
        await ExecuteUserDbAsync(userId, async db =>
        {
            db.CodingAttempts.Add(new CodingAttempt
            {
                Id = Guid.NewGuid(),
                ChallengeKey = challengeKey,
                Language = "csharp",
                CareerProfileKey = effectiveProfileKey,
                Code = "code",
                Status = status,
                PassedTests = passed,
                TotalTests = total,
                Result = $$"""{"status":"{{status}}","passedTests":{{passed}},"totalTests":{{total}},"tests":[],"compileError":null,"runtimeError":null,"timedOut":false}""",
                CreatedAt = createdAt,
            });
            await db.SaveChangesAsync(Ct);
        });
    }

    private static string UniqueEmail(string prefix) => $"{prefix}-{Guid.NewGuid():N}@example.test";

    private static async Task<JsonElement> GetReviewAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/review", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static async Task<JsonElement> CompleteAsync(
        HttpClient client,
        string token,
        string source,
        string itemKey)
    {
        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/review/complete",
            token,
            new { source, itemKey });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static async Task AssertNotFoundAsync(
        HttpClient client,
        string token,
        string source,
        string itemKey)
    {
        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/review/complete",
            token,
            new { source, itemKey });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("REVIEW_ITEM_NOT_FOUND", body.GetProperty("code").GetString());
        Assert.Equal("Review item not found.", body.GetProperty("detail").GetString());
    }

    private sealed record CodingAttemptSnapshot(
        Guid UserId,
        Guid Id,
        string ChallengeKey,
        string Language,
        string CareerProfileKey,
        string Code,
        string Status,
        int PassedTests,
        int TotalTests,
        string Result,
        string? Feedback,
        string? FeedbackPromptVersion,
        string? FeedbackModelId,
        DateTimeOffset? FeedbackAt,
        DateTimeOffset CreatedAt);
}
