using System.Net;
using System.Text.Json;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Endpoints;

[Collection("api")]
public sealed class VoiceConsentTests(ApiFactory factory)
{
    private const string Current = "2026-12-19-user-keys";
    private static readonly DateTimeOffset Older = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Bootstrap_starts_never_then_accept_current_then_withdrawn()
    {
        await SeedVoiceAsync(null, null, null);
        using var host = factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var bootstrap = await ReadJson(await client.GetAsync("/api/v1/bootstrap", TestContext.Current.CancellationToken));
        Assert.Equal("never", bootstrap.GetProperty("voiceConsentState").GetString());
        Assert.Equal(Current, bootstrap.GetProperty("voiceConsentVersion").GetString());

        var accepted = await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/settings/voice-consent", token,
            new { version = Current });
        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);

        bootstrap = await ReadJson(await client.GetAsync("/api/v1/bootstrap", TestContext.Current.CancellationToken));
        Assert.Equal("current", bootstrap.GetProperty("voiceConsentState").GetString());

        var withdrawn = await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/settings/voice-consent", token, null);
        Assert.Equal(HttpStatusCode.NoContent, withdrawn.StatusCode);

        bootstrap = await ReadJson(await client.GetAsync("/api/v1/bootstrap", TestContext.Current.CancellationToken));
        Assert.Equal("withdrawn", bootstrap.GetProperty("voiceConsentState").GetString());
    }

    [Fact]
    public async Task Accept_stale_version_is_409_CONSENT_VERSION_MISMATCH()
    {
        await SeedVoiceAsync(null, null, null);
        using var host = factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/settings/voice-consent", token,
            new { version = "2025-01-01" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ReadJson(response);
        Assert.Equal("CONSENT_VERSION_MISMATCH", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Settings_returns_voice_consent_view()
    {
        await SeedVoiceAsync(Older, Current, Older.AddDays(1));
        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);

        var consent = (await ReadJson(await client.GetAsync("/api/v1/settings", TestContext.Current.CancellationToken)))
            .GetProperty("voiceConsent");

        Assert.Equal("withdrawn", consent.GetProperty("state").GetString());
        Assert.Equal(Current, consent.GetProperty("acceptedVersion").GetString());
        Assert.Equal(Older, consent.GetProperty("acceptedAt").GetDateTimeOffset());
        Assert.Equal(Older.AddDays(1), consent.GetProperty("withdrawnAt").GetDateTimeOffset());
        Assert.Equal(Current, consent.GetProperty("currentVersion").GetString());
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("DELETE")]
    public async Task Voice_consent_without_token_is_400(string method)
    {
        await SeedVoiceAsync(null, null, null);
        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);
        using var request = new HttpRequestMessage(new HttpMethod(method), "/api/v1/settings/voice-consent");
        if (method == "POST")
        {
            request.Content = System.Net.Http.Json.JsonContent.Create(new { version = Current });
        }

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Voice_consent_unauthenticated_is_401()
    {
        using var host = factory.WithConfig();
        var client = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });

        var response = await client.SendAsync(
            new HttpRequestMessage(HttpMethod.Post, "/api/v1/settings/voice-consent")
            {
                Content = System.Net.Http.Json.JsonContent.Create(new { version = Current }),
            },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Accept_and_withdraw_audit()
    {
        await SeedVoiceAsync(null, null, null);
        using var host = factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/settings/voice-consent", token, new { version = Current });
        await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/settings/voice-consent", token, null);

        await using var db = factory.CreateDbContext();
        Assert.True(await db.AuditEvents.AnyAsync(e => e.EventType == "voice-consent.accepted", TestContext.Current.CancellationToken));
        Assert.True(await db.AuditEvents.AnyAsync(e => e.EventType == "voice-consent.withdrawn", TestContext.Current.CancellationToken));
    }

    private async Task SeedVoiceAsync(DateTimeOffset? consentAt, string? version, DateTimeOffset? withdrawnAt)
    {
        await using var db = factory.CreateDbContext();
        var settings = await db.AppSettings.SingleAsync(TestContext.Current.CancellationToken);
        settings.VoiceConsentAt = consentAt;
        settings.VoiceConsentVersion = version;
        settings.VoiceConsentWithdrawnAt = withdrawnAt;
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<JsonElement> ReadJson(HttpResponseMessage response) =>
        await ApiClient.ReadJson(response);
}

