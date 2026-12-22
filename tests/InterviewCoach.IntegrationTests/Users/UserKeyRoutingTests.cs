using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Settings;
using InterviewCoach.Domain.Users;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace InterviewCoach.IntegrationTests.Users;

[Collection("api")]
public sealed class UserKeyRoutingTests(ApiFactory factory)
{
    private const string CurrentAiConsent = "2026-12-22-grounded-explainer";
    private const string CurrentVoiceConsent = "2026-12-19-user-keys";
    private const string AppManagedKey = "test-gemini-key";
    private const string UserKey = "AIza-e2e-user-key-9988";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task New_user_onboarding_with_saved_key_routes_text_and_live_calls_and_persists_free_tier()
    {
        var verifier = new FakeGeminiKeyVerifier();
        var logs = new CapturingLoggerProvider();
        var freeTierQuota = false;
        var handler = new FakeGeminiHttpHandler();
        handler.Respond = (request, _) =>
        {
            var url = request.RequestUri?.ToString() ?? string.Empty;
            if (url.Contains("/auth_tokens", StringComparison.Ordinal))
            {
                return freeTierQuota
                    ? FakeGeminiHttpHandler.Json(HttpStatusCode.TooManyRequests, FakeGeminiHttpHandler.FreeTierQuotaBody())
                    : FakeGeminiHttpHandler.Json(HttpStatusCode.OK, """{"name":"auth_tokens/fake-token"}""");
            }

            var content = url.Contains("test-economy", StringComparison.Ordinal)
                ? """{"title":"Backend Engineer","company":"Acme","summary":"Build reliable APIs.","seniority":"mid","requiredSkills":[],"niceToHaveSkills":[],"responsibilities":[]}"""
                : """{"question":"Opening question?","isFollowUp":false,"questionType":"concept"}""";
            return FakeGeminiHttpHandler.Json(HttpStatusCode.OK, FakeGeminiHttpHandler.ModelReply(content));
        };

        using var host = factory.WithGeminiTestBoundary(handler, verifier, ("Gemini:ApiKey", AppManagedKey))
            .WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        var (client, token) = await ApiClient.SignedInAsync(
            host,
            email: "e2e-route@example.test",
            completeOnboarding: false);

        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(client, HttpMethod.Put, "/api/v1/developer-profile", token,
            new { displayName = "Route User", currentRole = "Engineer" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(client, HttpMethod.Put, "/api/v1/career-profile-selections", token,
            new { profileKeys = new[] { "dotnet-backend-engineer", "ai-engineer" }, primaryProfileKey = "ai-engineer" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(client, HttpMethod.Put, "/api/v1/settings/gemini-key", token,
            new { apiKey = UserKey })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/settings/consent", token,
            new { version = CurrentAiConsent })).StatusCode);
        Assert.Contains(UserKey, Assert.Single(verifier.Keys));

        var bootstrap = await ApiClient.ReadJson(await client.GetAsync("/api/v1/bootstrap", Ct));
        Assert.True(bootstrap.GetProperty("onboarding").GetProperty("complete").GetBoolean());
        var access = bootstrap.GetProperty("aiAccess");
        Assert.True(access.GetProperty("aiAvailable").GetBoolean());
        Assert.Equal("active", access.GetProperty("keyState").GetString());
        Assert.Equal("personal", access.GetProperty("keySource").GetString());
        Assert.Equal("unknown", access.GetProperty("tier").GetString());

        var document = await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/job-descriptions", token,
            new { text = "Build reliable .NET APIs for a payments team." });
        Assert.Equal(HttpStatusCode.Created, document.StatusCode);
        var documentBody = await ApiClient.ReadJson(document);
        Assert.Equal("completed", documentBody.GetProperty("latestVersion").GetProperty("analysisStatus").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/settings/voice-consent", token,
            new { version = CurrentVoiceConsent })).StatusCode);
        var created = await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/interviews", token, new
        {
            careerProfileKey = "ai-engineer",
            targetLevel = "mid",
            mode = "interview",
            channel = "voice",
            durationLimitMinutes = 30,
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var interviewId = (await ApiClient.ReadJson(created)).GetProperty("interview").GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(client, HttpMethod.Post,
            $"/api/v1/interviews/{interviewId}/start", token, null)).StatusCode);

        var live = await ApiClient.SendAsync(client, HttpMethod.Post,
            $"/api/v1/interviews/{interviewId}/live-token", token, null);
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal("auth_tokens/fake-token", (await ApiClient.ReadJson(live)).GetProperty("token").GetString());

        Assert.NotEmpty(handler.Calls);
        Assert.All(handler.Calls, call => Assert.Equal(UserKey, call.ApiKey));
        Assert.Contains(handler.Calls, call => call.Url.Contains(":generateContent", StringComparison.Ordinal));
        Assert.Contains(handler.Calls, call => call.Url.Contains("/auth_tokens", StringComparison.Ordinal));
        Assert.DoesNotContain(handler.Calls, call => call.ApiKey == AppManagedKey);

        var keyBeforeQuota = await ApiClient.ReadJson(await client.GetAsync("/api/v1/settings/gemini-key", Ct));
        Assert.Equal("unknown", keyBeforeQuota.GetProperty("tier").GetString());

        freeTierQuota = true;
        var quota = await ApiClient.SendAsync(client, HttpMethod.Post,
            $"/api/v1/interviews/{interviewId}/live-token", token, null);
        Assert.Equal(HttpStatusCode.TooManyRequests, quota.StatusCode);
        var problem = await ApiClient.ReadJson(quota);
        Assert.Equal("GEMINI_FREE_TIER_QUOTA", problem.GetProperty("code").GetString());
        Assert.Equal("free", problem.GetProperty("tier").GetString());
        Assert.Equal(42, problem.GetProperty("retryAfterSeconds").GetInt32());
        Assert.Contains("Wait 42s", problem.GetProperty("detail").GetString(), StringComparison.Ordinal);

        var keyAfterQuota = await ApiClient.ReadJson(await client.GetAsync("/api/v1/settings/gemini-key", Ct));
        Assert.Equal("free", keyAfterQuota.GetProperty("tier").GetString());
        Assert.NotEqual(JsonValueKind.Null, keyAfterQuota.GetProperty("tierObservedAt").ValueKind);
        var bootstrapAfterQuota = await ApiClient.ReadJson(await client.GetAsync("/api/v1/bootstrap", Ct));
        Assert.Equal("free", bootstrapAfterQuota.GetProperty("aiAccess").GetProperty("tier").GetString());

        Assert.DoesNotContain(logs.Messages, message => message.Contains(UserKey, StringComparison.Ordinal));
    }
}
