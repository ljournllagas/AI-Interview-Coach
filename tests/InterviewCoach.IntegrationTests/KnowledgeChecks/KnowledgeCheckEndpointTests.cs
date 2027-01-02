using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using InterviewCoach.Domain.Certificates;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.KnowledgeChecks;

[Collection("api-progress")]
public sealed class KnowledgeCheckEndpointTests(ApiFactory factory) : IAsyncLifetime
{
    private const string DotNet = "dotnet-backend-engineer";
    private const string Setting = "Features:KnowledgeChecks";
    private const string DraftSetting = "Features:DraftKnowledgeChecks";
    private const string Path = "/api/v1/knowledge-checks";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await ClearAsync();

    public async ValueTask DisposeAsync() => await ClearAsync();

    [Fact]
    public async Task Routes_need_sign_in_onboarding_antiforgery_and_are_never_cached()
    {
        using var host = Host();
        using var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await ApiClient.SendAsync(anonymous, HttpMethod.Get, $"{Path}/{DotNet}", null, null)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await ApiClient.SendAsync(anonymous, HttpMethod.Post, $"{Path}/{DotNet}/attempts", null, new { })).StatusCode);

        var (early, _, _) = await SignInAsync(host, completeOnboarding: false);
        var gated = await early.GetAsync($"{Path}/{DotNet}", Ct);
        Assert.Equal(HttpStatusCode.Forbidden, gated.StatusCode);
        Assert.Equal("ONBOARDING_REQUIRED", (await ApiClient.ReadJson(gated)).GetProperty("code").GetString());

        var (client, token, userId) = await SignInAsync(host);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await ApiClient.SendAsync(client, HttpMethod.Post, $"{Path}/{DotNet}/attempts", null, null)).StatusCode);
        Assert.Equal(0, await CountAsync(userId));

        foreach (var response in new[]
        {
            await StartAsync(client, token),
            await StartAsync(client, token),
            await client.GetAsync($"{Path}/{DotNet}", Ct),
            await client.GetAsync($"{Path}/nope", Ct),
        })
        {
            Assert.True(response.Headers.CacheControl?.NoStore, response.RequestMessage!.RequestUri!.ToString());
        }
    }

    [Fact]
    public async Task Start_creates_30_questions_and_hides_the_answers()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        var before = await StatusAsync(client);
        Assert.True(before.GetProperty("offered").GetBoolean());
        Assert.Equal("not_started", before.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, before.GetProperty("openAttempt").ValueKind);
        Assert.Equal(JsonValueKind.Null, before.GetProperty("lastAttempt").ValueKind);

        var response = await StartAsync(client, token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync(Ct);
        var attempt = JsonDocument.Parse(raw).RootElement;
        var id = attempt.GetProperty("id").GetGuid();
        Assert.Equal($"/api/v1/knowledge-check-attempts/{id}", response.Headers.Location?.ToString());
        Assert.Equal(DotNet, attempt.GetProperty("careerProfileKey").GetString());
        Assert.Equal(".NET Backend Engineer", attempt.GetProperty("profileName").GetString());
        Assert.Equal(JsonValueKind.Null, attempt.GetProperty("result").ValueKind);
        var questions = attempt.GetProperty("questions").EnumerateArray().ToList();
        Assert.Equal(30, questions.Count);
        Assert.Equal(30, questions.Select(question => question.GetProperty("id").GetString()).Distinct().Count());
        Assert.All(questions, question =>
        {
            Assert.Equal(4, question.GetProperty("options").GetArrayLength());
            Assert.NotEqual("", question.GetProperty("competencyName").GetString());
        });

        var status = await client.GetAsync($"{Path}/{DotNet}", Ct);
        var statusRaw = await status.Content.ReadAsStringAsync(Ct);
        foreach (var body in new[] { raw, statusRaw })
        {
            Assert.DoesNotContain("correctIndex", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("explanation", body, StringComparison.OrdinalIgnoreCase);
        }

        var again = await StartAsync(client, token);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(id, (await ApiClient.ReadJson(again)).GetProperty("id").GetGuid());
        Assert.Equal(1, await CountAsync(userId));

        var after = JsonDocument.Parse(statusRaw).RootElement;
        Assert.Equal("in_progress", after.GetProperty("state").GetString());
        Assert.Equal(id, after.GetProperty("openAttempt").GetProperty("id").GetGuid());
        Assert.Equal(0, after.GetProperty("openAttempt").GetProperty("answered").GetInt32());
    }

    [Fact]
    public async Task Two_starts_at_once_make_one_attempt()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);

        var responses = await Task.WhenAll(StartAsync(client, token), StartAsync(client, token));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Created],
            responses.Select(response => response.StatusCode).Order());
        Assert.Equal(
            (await ApiClient.ReadJson(responses[0])).GetProperty("id").GetGuid(),
            (await ApiClient.ReadJson(responses[1])).GetProperty("id").GetGuid());
        Assert.Equal(1, await CountAsync(userId));
    }

    [Fact]
    public async Task A_failed_try_waits_24_hours_and_a_pass_ends_the_tries()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        var first = await ApiClient.ReadJson(await StartAsync(client, token));
        var firstId = first.GetProperty("id").GetGuid();

        var submittedAt = await SetSubmittedAsync(userId, firstId, TimeSpan.FromHours(23), 23);
        var refused = await StartAsync(client, token);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        var problem = await ApiClient.ReadJson(refused);
        Assert.Equal("KNOWLEDGE_CHECK_WAIT", problem.GetProperty("code").GetString());
        Assert.Equal(submittedAt.AddHours(24), problem.GetProperty("nextAttemptAt").GetDateTimeOffset());

        var waiting = await StatusAsync(client);
        Assert.Equal("waiting", waiting.GetProperty("state").GetString());
        Assert.Equal(submittedAt.AddHours(24), waiting.GetProperty("nextAttemptAt").GetDateTimeOffset());
        Assert.Equal(23, waiting.GetProperty("lastAttempt").GetProperty("correctCount").GetInt32());
        Assert.False(waiting.GetProperty("lastAttempt").GetProperty("passed").GetBoolean());

        await SetSubmittedAsync(userId, firstId, TimeSpan.FromHours(25), 23);
        var ready = await StatusAsync(client);
        Assert.Equal("waiting", ready.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, ready.GetProperty("nextAttemptAt").ValueKind);
        var retry = await StartAsync(client, token);
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        var second = await ApiClient.ReadJson(retry);
        Assert.Empty(QuestionIds(first).Intersect(QuestionIds(second)));

        var secondId = second.GetProperty("id").GetGuid();
        await SetSubmittedAsync(userId, secondId, TimeSpan.FromHours(1), 24);
        var passed = await StartAsync(client, token);
        Assert.Equal(HttpStatusCode.Conflict, passed.StatusCode);
        Assert.Equal("KNOWLEDGE_CHECK_PASSED", (await ApiClient.ReadJson(passed)).GetProperty("code").GetString());
        var done = await StatusAsync(client);
        Assert.Equal("passed", done.GetProperty("state").GetString());
        Assert.Equal(secondId, done.GetProperty("lastAttempt").GetProperty("id").GetGuid());
        Assert.Equal(JsonValueKind.Null, done.GetProperty("nextAttemptAt").ValueKind);
    }

    [Fact]
    public async Task Not_offered_unless_the_settings_allow_it()
    {
        using var host = factory.WithConfig((Setting, "false"), (DraftSetting, "false"));
        var (client, token, userId) = await SignInAsync(host);
        var settings = host.Services.GetRequiredService<IConfiguration>();

        async Task AssertNotOfferedAsync()
        {
            Assert.False((await StatusAsync(client)).GetProperty("offered").GetBoolean());
            var refused = await StartAsync(client, token);
            Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
            Assert.Equal(
                "KNOWLEDGE_CHECK_NOT_OFFERED",
                (await ApiClient.ReadJson(refused)).GetProperty("code").GetString());
        }

        await AssertNotOfferedAsync();
        Assert.Equal(0, await CountAsync(userId));

        // The draft setting alone offers nothing. KnowledgeCheckSettingsTests covers a draft bank, because no bank is a draft now.
        settings[DraftSetting] = "true";
        await AssertNotOfferedAsync();
        Assert.Equal(0, await CountAsync(userId));

        // The setup of production: a reviewed bank and the first setting. The server reads the settings on each request.
        settings[DraftSetting] = "false";
        settings[Setting] = "true";
        Assert.Equal(HttpStatusCode.Created, (await StartAsync(client, token)).StatusCode);

        // An open attempt does not get past the setting.
        settings[Setting] = "false";
        await AssertNotOfferedAsync();
        Assert.Equal("in_progress", (await StatusAsync(client)).GetProperty("state").GetString());
    }

    [Fact]
    public async Task An_open_attempt_shows_its_stored_copy()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        var id = (await ApiClient.ReadJson(await StartAsync(client, token))).GetProperty("id").GetGuid();
        using (ApiFactory.UserScope(userId))
        {
            await using var db = factory.CreateDbContextForUser(userId);
            var row = await db.KnowledgeCheckAttempts.SingleAsync(item => item.Id == id, Ct);
            var paper = JsonNode.Parse(row.Questions)!;
            paper["questions"]![0]!["text"] = "The stored text.";
            row.Questions = paper.ToJsonString();
            await db.SaveChangesAsync(Ct);
        }

        var again = await ApiClient.ReadJson(await StartAsync(client, token));

        Assert.Equal("The stored text.", again.GetProperty("questions")[0].GetProperty("text").GetString());
    }

    [Theory]
    [InlineData(Certificate.KnowledgeCheck, "created")]
    [InlineData(Certificate.CodingTrack, "not_started")]
    public async Task Only_a_knowledge_check_certificate_makes_the_state_created(string kind, string state)
    {
        using var host = Host();
        var (client, _, userId) = await SignInAsync(host);
        using (ApiFactory.UserScope(userId))
        {
            await using var db = factory.CreateDbContextForUser(userId);
            db.Certificates.Add(new Certificate
            {
                Kind = kind,
                CareerProfileKey = DotNet,
                HolderName = "Ada",
                Code = Guid.NewGuid().ToString("N")[..12],
                Facts = "{}",
                RulesVersion = 1,
                IssuedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync(Ct);
        }

        Assert.Equal(state, (await StatusAsync(client)).GetProperty("state").GetString());
    }

    [Fact]
    public async Task An_unknown_profile_is_404()
    {
        using var host = Host();
        var (client, token, _) = await SignInAsync(host);

        foreach (var response in new[]
        {
            await client.GetAsync($"{Path}/nope", Ct),
            await StartAsync(client, token, "nope"),
        })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("CAREER_PROFILE_NOT_FOUND", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        }
    }

    private WebApplicationFactory<Program> Host() =>
        factory.WithConfig((Setting, "true"), (DraftSetting, "true"));

    private static Task<HttpResponseMessage> StartAsync(HttpClient client, string token, string profile = DotNet) =>
        ApiClient.SendAsync(client, HttpMethod.Post, $"{Path}/{profile}/attempts", token, null);

    private static async Task<JsonElement> StatusAsync(HttpClient client)
    {
        var response = await client.GetAsync($"{Path}/{DotNet}", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static List<string?> QuestionIds(JsonElement attempt) =>
        attempt.GetProperty("questions").EnumerateArray().Select(item => item.GetProperty("id").GetString()).ToList();

    private async Task<(HttpClient Client, string Token, Guid UserId)> SignInAsync(
        WebApplicationFactory<Program> host,
        bool completeOnboarding = true)
    {
        var email = $"knowledge-{Guid.NewGuid():N}@example.test";
        var (client, token) = await ApiClient.SignedInAsync(host, email: email, completeOnboarding: completeOnboarding);
        await using var db = factory.CreateDbContext();
        var userId = await db.Users.Where(row => row.Email == email).Select(row => row.Id).SingleAsync(Ct);
        return (client, token, userId);
    }

    private async Task<int> CountAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        return await db.KnowledgeCheckAttempts.CountAsync(Ct);
    }

    // Whole seconds, because PostgreSQL keeps microseconds only.
    private async Task<DateTimeOffset> SetSubmittedAsync(Guid userId, Guid id, TimeSpan ago, int correct)
    {
        var at = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.Subtract(ago).ToUnixTimeSeconds());
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        await db.KnowledgeCheckAttempts.Where(row => row.Id == id).ExecuteUpdateAsync(
            setters => setters.SetProperty(row => row.SubmittedAt, at).SetProperty(row => row.CorrectCount, correct),
            Ct);
        return at;
    }

    private async Task ClearAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM knowledge_check_attempts;", Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM certificates;", Ct);
    }
}
