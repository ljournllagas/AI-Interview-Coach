using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Interviews;

[Collection("api-voice")]
public sealed class InterviewVoiceCreateTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private const string ProfileKey = "dotnet-backend-engineer";

    [Fact]
    public async Task Voice_create_prices_voice_reservation_from_live_rate()
    {
        var ai = new FakeAiProvider { Respond = _ => throw new InvalidOperationException("Creation must not call AI.") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/interviews", token, Body(channel: "voice"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        var interview = body.GetProperty("interview");
        Assert.Equal("voice", interview.GetProperty("channel").GetString());
        var id = interview.GetProperty("id").GetGuid();

        // Live: 1500 in * $3/1M + 750 out * $12/1M = $0.0135/min * 56.5 * 30 = 22.88 PHP.
        Assert.Equal(22.88m, interview.GetProperty("reservationPhp").GetDecimal());

        await using var db = Factory.CreateDbContext();
        var row = await db.Interviews.AsNoTracking().SingleAsync(r => r.Id == id, Ct);
        Assert.Equal("voice-live-2", row.VoicePromptVersion);
        Assert.Equal("test-live", row.LiveModelId);
        using var plan = JsonDocument.Parse(row.Plan);
        var mix = plan.RootElement.GetProperty("questionTypeMix");
        Assert.False(mix.TryGetProperty("codeWriting", out _));
        Assert.Equal(1m, mix.EnumerateObject().Sum(entry => entry.Value.GetDecimal()));
        Assert.Equal(0.25m, mix.GetProperty("concept").GetDecimal());
        var ledger = await db.AiUsageLedger.AsNoTracking()
            .SingleAsync(entry => entry.OperationId == $"interview:{id}:reservation", Ct);
        Assert.Equal("test-live", ledger.ModelId);
        Assert.Equal(22.88m, ledger.EstimatedCostPhp);
    }

    [Fact]
    public async Task Voice_start_without_current_voice_consent_is_403_and_stays_ready()
    {
        await SetVoiceConsentAsync(null, null, null);
        var interviewId = await CreateVoiceAsync();

        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/interviews/{interviewId}/start", token, null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("VOICE_CONSENT_REQUIRED", body.GetProperty("code").GetString());
        Assert.Equal("Accept the voice notice to start a voice session.", body.GetProperty("detail").GetString());

        await using var db = Factory.CreateDbContext();
        var row = await db.Interviews.AsNoTracking().SingleAsync(r => r.Id == interviewId, Ct);
        Assert.Equal(InterviewStatuses.Ready, row.Status);
    }

    [Fact]
    public async Task Voice_start_with_consent_activates_without_turn_or_ai_call()
    {
        var ai = new FakeAiProvider { Respond = _ => throw new InvalidOperationException("Voice start must not call AI.") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        await SetVoiceConsentAsync(DateTimeOffset.UtcNow, "2026-12-19-user-keys", null);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/interviews", token, Body(channel: "voice"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await ApiClient.ReadJson(created)).GetProperty("interview").GetProperty("id").GetGuid();

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/interviews/{id}/start", token, null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("latestTurn").ValueKind);
        Assert.Equal("active", body.GetProperty("interview").GetProperty("status").GetString());
        Assert.Empty(ai.Calls);

        await using var db = Factory.CreateDbContext();
        var row = await db.Interviews.AsNoTracking().SingleAsync(r => r.Id == id, Ct);
        Assert.Equal(InterviewStatuses.Active, row.Status);
        Assert.NotNull(row.StartedAt);
        Assert.False(await db.InterviewTurns.AnyAsync(t => t.InterviewId == id, Ct));

        // Starting again returns the same envelope.
        var again = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/interviews/{id}/start", token, null);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
    }

    [Fact]
    public async Task Text_start_still_creates_opening_turn()
    {
        var ai = new FakeAiProvider
        {
            Respond = _ => new InterviewCoach.Infrastructure.Interviews.TurnModel("Tell me about caching.", false, "concept"),
        };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/interviews", token, Body(channel: "text"));
        var id = (await ApiClient.ReadJson(created)).GetProperty("interview").GetProperty("id").GetGuid();

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/interviews/{id}/start", token, null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = Factory.CreateDbContext();
        Assert.True(await db.InterviewTurns.AnyAsync(t => t.InterviewId == id, Ct));
    }

    [Fact]
    public async Task Voice_start_unauthenticated_is_401_and_without_antiforgery_is_400()
    {
        await SetVoiceConsentAsync(DateTimeOffset.UtcNow, "2026-12-19-user-keys", null);
        var id = await CreateVoiceAsync();
        using var host = Factory.WithConfig();

        var anon = host.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        var unauthenticated = await anon.PostAsync($"/api/v1/interviews/{id}/start", null, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);

        var (client, _) = await ApiClient.SignedInAsync(host);
        var noToken = await client.PostAsync($"/api/v1/interviews/{id}/start", null, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
    }

    private async Task<Guid> CreateVoiceAsync()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/interviews", token, Body(channel: "voice"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ApiClient.ReadJson(response)).GetProperty("interview").GetProperty("id").GetGuid();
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

    private static object Body(string channel) => new
    {
        careerProfileKey = ProfileKey,
        targetLevel = "mid",
        mode = "interview",
        channel,
        durationLimitMinutes = 30,
    };
}

