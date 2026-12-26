using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Interviews;

[Collection("api-voice")]
public sealed class LiveTokenTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private const string ProfileKey = "dotnet-backend-engineer";

    [Fact]
    public async Task Text_channel_is_409_voice_message()
    {
        var id = await CreateAsync("text", start: true);
        var fake = new FakeLiveTokenIssuer();
        using var host = Factory.WithLiveTokenFake(fake);
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/live-token", token, null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("INTERVIEW_INVALID_STATE", body.GetProperty("code").GetString());
        Assert.Equal("This interview isn't a voice interview.", body.GetProperty("detail").GetString());
        Assert.Empty(fake.Requests);
    }

    [Fact]
    public async Task Ready_voice_is_409_not_active()
    {
        var id = await CreateAsync("voice", start: false);
        using var host = Factory.WithLiveTokenFake(new FakeLiveTokenIssuer());
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/live-token", token, null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("This interview isn't active.", (await ApiClient.ReadJson(response)).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task No_voice_consent_is_403()
    {
        var id = await CreateAsync("voice", start: true);
        await SetVoiceConsentAsync(null, null, null);
        using var host = Factory.WithLiveTokenFake(new FakeLiveTokenIssuer());
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/live-token", token, null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("VOICE_CONSENT_REQUIRED", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task No_ai_consent_is_403_consent_required()
    {
        var id = await CreateAsync("voice", start: true);
        await using (var db = Factory.CreateDbContext())
        {
            var settings = await db.AppSettings.SingleAsync(Ct);
            settings.AiConsentAt = null;
            settings.AiConsentVersion = null;
            await db.SaveChangesAsync(Ct);
        }

        using var host = Factory.WithLiveTokenFake(new FakeLiveTokenIssuer());
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/live-token", token, null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("CONSENT_REQUIRED", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Released_reservation_is_409_budget_limit()
    {
        var id = await CreateAsync("voice", start: true);
        await using (var db = Factory.CreateDbContext())
        {
            var operationId = $"interview:{id}:reservation";
            await db.Database.ExecuteSqlAsync(
                $"UPDATE ai_usage_ledger SET reservation_status = 'released' WHERE operation_id = {operationId}", Ct);
        }

        using var host = Factory.WithLiveTokenFake(new FakeLiveTokenIssuer());
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/live-token", token, null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("AI_BUDGET_LIMIT_REACHED", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Success_logs_the_token_issue_with_the_connection_headers()
    {
        var id = await CreateAsync("voice", start: true);
        var log = new RecordingVoiceEventLog();
        using var host = Factory.WithLiveTokenFake(new FakeLiveTokenIssuer(), log);
        var (client, token) = await ApiClient.SignedInAsync(host);

        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/interviews/{id}/live-token");
        request.Headers.Add("X-CSRF-TOKEN", token);
        request.Headers.Add("X-Voice-Connection-Id", "conn-token-1");
        request.Headers.Add("X-Voice-Attempt", "2");
        var response = await client.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var entry = Assert.Single(log.Events, item => item.EventName == "voice.api.token.issued");
        Assert.Equal("api", entry.Source);
        Assert.Equal("info", entry.Level);
        Assert.Equal(id, entry.Fields.GetProperty("interviewId").GetGuid());
        Assert.Equal("conn-token-1", entry.Fields.GetProperty("connectionId").GetString());
        Assert.Equal(2, entry.Fields.GetProperty("attempt").GetInt32());
        Assert.Equal("test-live", entry.Fields.GetProperty("modelId").GetString());
        Assert.True(entry.Fields.GetProperty("latencyMs").GetInt32() >= 0);
    }

    [Fact]
    public async Task Missing_voice_consent_logs_a_rejection_with_the_connection_id()
    {
        var id = await CreateAsync("voice", start: true);
        await SetVoiceConsentAsync(null, null, null);
        var log = new RecordingVoiceEventLog();
        using var host = Factory.WithLiveTokenFake(new FakeLiveTokenIssuer(), log);
        var (client, token) = await ApiClient.SignedInAsync(host);

        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/interviews/{id}/live-token");
        request.Headers.Add("X-CSRF-TOKEN", token);
        request.Headers.Add("X-Voice-Connection-Id", "conn-reject-1");
        var response = await client.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var entry = Assert.Single(log.Events, item => item.EventName == "voice.api.token.rejected");
        Assert.Equal("warning", entry.Level);
        Assert.Equal(id, entry.Fields.GetProperty("interviewId").GetGuid());
        Assert.Equal("conn-reject-1", entry.Fields.GetProperty("connectionId").GetString());
        Assert.Equal("voice_consent_required", entry.Fields.GetProperty("reason").GetString());
    }

    [Fact]
    public async Task Success_returns_constrained_url_and_fake_saw_live_model()
    {
        var id = await CreateAsync("voice", start: true);
        var fake = new FakeLiveTokenIssuer();
        using var host = Factory.WithLiveTokenFake(fake);
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/live-token", token, null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("test-live-token", body.GetProperty("token").GetString());
        Assert.Equal("test-live", body.GetProperty("model").GetString());
        Assert.True(body.GetProperty("expiresAt").GetDateTimeOffset() > DateTimeOffset.UtcNow);
        Assert.True(body.GetProperty("newSessionExpiresAt").GetDateTimeOffset() > DateTimeOffset.UtcNow);
        var url = body.GetProperty("websocketUrl").GetString()!;
        Assert.StartsWith("wss://", url);
        Assert.Contains("BidiGenerateContentConstrained", url);

        var request = Assert.Single(fake.Requests);
        Assert.Equal("test-live", request.ModelId);
        await using var planDb = Factory.CreateDbContext();
        var planJson = await planDb.Interviews.AsNoTracking().Where(r => r.Id == id).Select(r => r.Plan).SingleAsync(Ct);
        using var planDoc = JsonDocument.Parse(planJson);
        var displayName = planDoc.RootElement.GetProperty("competencies")[0].GetProperty("displayName").GetString()!;
        Assert.Contains(displayName, request.SystemInstruction);

        await using var db = Factory.CreateDbContext();
        var row = await db.Interviews.AsNoTracking().SingleAsync(r => r.Id == id, Ct);
        Assert.False(string.IsNullOrWhiteSpace(row.VoiceNextCompetency));
    }

    [Fact]
    public async Task Live_token_response_carries_no_secret_or_instruction()
    {
        var id = await CreateAsync("voice", start: true);
        using var host = Factory.WithLiveTokenFake(new FakeLiveTokenIssuer());
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/live-token", token, null);
        var raw = await response.Content.ReadAsStringAsync(Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("test-gemini-key", raw);
        Assert.DoesNotContain("You are the interviewer", raw);
    }

    [Fact]
    public async Task A_themed_session_carries_the_round_and_asks_the_unanswered_theme_again()
    {
        var id = await CreateAsync("voice", start: true);
        var fake = new FakeLiveTokenIssuer();
        using var host = Factory.WithLiveTokenFake(fake);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var path = $"/api/v1/interviews/{id}/live-token";
        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(client, HttpMethod.Post, path, token, null)).StatusCode);
        Assert.Contains(BehavioralThemes.OpeningQuestion, fake.Requests[0].SystemInstruction);

        BehavioralTheme theme;
        await using (var db = Factory.CreateDbContext())
        {
            var plan = await db.Interviews.AsNoTracking().Where(r => r.Id == id).Select(r => r.Plan).SingleAsync(Ct);
            theme = BehavioralThemes.Find(Assert.Single(new InterviewPlanner().Parse(plan).BehavioralThemes))!;
            var now = DateTimeOffset.UtcNow;
            InterviewTurn Turn(int sequence, string key, string? answer) => new()
            {
                Id = Guid.NewGuid(),
                InterviewId = id,
                Sequence = sequence,
                Question = "Spoken wording.",
                Answer = answer,
                CompetencyKey = key,
                QuestionType = "behavioral",
                CreatedAt = now,
                AnsweredAt = answer is null ? null : now,
            };
            db.InterviewTurns.AddRange(
                Turn(2, theme.Key, answer: null),
                Turn(1, BehavioralThemes.IntroductionKey, "I am a developer."));
            await db.SaveChangesAsync(Ct);
        }

        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(client, HttpMethod.Post, path, token, null)).StatusCode);

        var instruction = fake.Requests[1].SystemInstruction;
        Assert.DoesNotContain(BehavioralThemes.OpeningQuestion, instruction);
        Assert.Contains("ask this question again first", instruction);
        Assert.Contains(theme.VoiceQuestion, instruction);
    }

    [Fact]
    public async Task Issuer_failure_is_503()
    {
        var id = await CreateAsync("voice", start: true);
        var fake = new FakeLiveTokenIssuer { Fail = new AiProviderUnavailableException() };
        using var host = Factory.WithLiveTokenFake(fake);
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/live-token", token, null);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("AI_PROVIDER_TEMPORARILY_UNAVAILABLE", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Unauthenticated_is_401_and_without_antiforgery_is_400()
    {
        var id = await CreateAsync("voice", start: true);
        using var host = Factory.WithLiveTokenFake(new FakeLiveTokenIssuer());

        var anon = host.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsync($"/api/v1/interviews/{id}/live-token", null, Ct)).StatusCode);

        var (client, _) = await ApiClient.SignedInAsync(host);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"/api/v1/interviews/{id}/live-token", null, Ct)).StatusCode);
    }

    [Fact]
    public async Task Missing_interview_is_404()
    {
        using var host = Factory.WithLiveTokenFake(new FakeLiveTokenIssuer());
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{Guid.NewGuid()}/live-token", token, null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("INTERVIEW_NOT_FOUND", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    private async Task<Guid> CreateAsync(string channel, bool start)
    {
        await SetVoiceConsentAsync(DateTimeOffset.UtcNow, "2026-12-19-user-keys", null);
        var ai = new FakeAiProvider
        {
            Respond = _ => new InterviewCoach.Infrastructure.Interviews.TurnModel("Opening question?", false, "concept"),
        };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/interviews", token, new
        {
            careerProfileKey = ProfileKey,
            targetLevel = "mid",
            mode = "interview",
            channel,
            durationLimitMinutes = 30,
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await ApiClient.ReadJson(created)).GetProperty("interview").GetProperty("id").GetGuid();
        if (start)
        {
            var started = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/start", token, null);
            Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        }

        return id;
    }

    private async Task SetVoiceConsentAsync(DateTimeOffset? at, string? version, DateTimeOffset? withdrawn)
    {
        await using var db = Factory.CreateDbContext();
        var settings = await db.AppSettings.SingleAsync(Ct);
        settings.VoiceConsentAt = at;
        settings.VoiceConsentVersion = version;
        settings.VoiceConsentWithdrawnAt = withdrawn;
        await db.SaveChangesAsync(Ct);
    }
}

