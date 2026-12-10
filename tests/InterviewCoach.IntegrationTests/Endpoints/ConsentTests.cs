using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Endpoints;

[Collection("api")]
public sealed class ConsentTests(ApiFactory factory)
{
    private const string Current = "2026-12-10";
    private static readonly DateTimeOffset Older = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Accept_current_sets_fields_clears_withdrawn_and_audits()
    {
        await SeedConsentAsync(Older, "2025-01-01", Older.AddDays(1));
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);
        var token = await CsrfToken(client);

        var response = await Send(client, HttpMethod.Post, "/api/v1/settings/consent", token,
            new { version = Current });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var settings = await GetSettings(client);
        var consent = settings.GetProperty("aiConsent");
        Assert.Equal("current", consent.GetProperty("state").GetString());
        Assert.Equal(Current, consent.GetProperty("acceptedVersion").GetString());
        Assert.NotEqual(JsonValueKind.Null, consent.GetProperty("acceptedAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, consent.GetProperty("withdrawnAt").ValueKind);

        await using var db = factory.CreateDbContext();
        var audit = await db.AuditEvents
            .Where(auditEvent => auditEvent.EventType == "consent.accepted")
            .OrderByDescending(auditEvent => auditEvent.CreatedAt)
            .FirstAsync(TestContext.Current.CancellationToken);
        using var metadata = JsonDocument.Parse(audit.Metadata);
        Assert.Single(metadata.RootElement.EnumerateObject());
        Assert.Equal(Current, metadata.RootElement.GetProperty("version").GetString());
    }

    [Fact]
    public async Task Accept_stale_version_is_409_CONSENT_VERSION_MISMATCH()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);
        var token = await CsrfToken(client);

        var response = await Send(client, HttpMethod.Post, "/api/v1/settings/consent", token,
            new { version = "2025-01-01" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ReadJson(response);
        Assert.Equal("CONSENT_VERSION_MISMATCH", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Withdraw_sets_withdrawn_only_and_audits()
    {
        await SeedConsentAsync(Older, Current, null);
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);
        var token = await CsrfToken(client);

        var response = await Send(client, HttpMethod.Delete, "/api/v1/settings/consent", token, null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var consent = (await GetSettings(client)).GetProperty("aiConsent");
        Assert.Equal("withdrawn", consent.GetProperty("state").GetString());
        Assert.Equal(Older, consent.GetProperty("acceptedAt").GetDateTimeOffset());
        Assert.Equal(Current, consent.GetProperty("acceptedVersion").GetString());
        Assert.NotEqual(JsonValueKind.Null, consent.GetProperty("withdrawnAt").ValueKind);

        await using var db = factory.CreateDbContext();
        var audit = await db.AuditEvents
            .Where(auditEvent => auditEvent.EventType == "consent.withdrawn")
            .OrderByDescending(auditEvent => auditEvent.CreatedAt)
            .FirstAsync(TestContext.Current.CancellationToken);
        using var metadata = JsonDocument.Parse(audit.Metadata);
        Assert.Single(metadata.RootElement.EnumerateObject());
        Assert.Equal(Current, metadata.RootElement.GetProperty("version").GetString());
    }

    [Fact]
    public async Task State_transitions_never_current_withdrawn_current()
    {
        await SeedConsentAsync(null, null, null);
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);
        var token = await CsrfToken(client);

        Assert.Equal("never", await State(client));

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await Send(client, HttpMethod.Post, "/api/v1/settings/consent", token, new { version = Current }))
                .StatusCode);
        Assert.Equal("current", await State(client));

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await Send(client, HttpMethod.Delete, "/api/v1/settings/consent", token, null)).StatusCode);
        Assert.Equal("withdrawn", await State(client));

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await Send(client, HttpMethod.Post, "/api/v1/settings/consent", token, new { version = Current }))
                .StatusCode);
        Assert.Equal("current", await State(client));
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("DELETE")]
    public async Task Consent_without_token_is_400(string method)
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);
        using var request = new HttpRequestMessage(new HttpMethod(method), "/api/v1/settings/consent");
        if (method == "POST")
        {
            request.Content = JsonContent.Create(new { version = Current });
        }

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private async Task SeedConsentAsync(DateTimeOffset? consentAt, string? version, DateTimeOffset? withdrawnAt)
    {
        await using var db = factory.CreateDbContext();
        var settings = await db.AppSettings.SingleAsync(TestContext.Current.CancellationToken);
        settings.AiConsentAt = consentAt;
        settings.AiConsentVersion = version;
        settings.AiConsentWithdrawnAt = withdrawnAt;
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<string> State(HttpClient client) =>
        (await GetSettings(client)).GetProperty("aiConsent").GetProperty("state").GetString()!;

    private static async Task<JsonElement> GetSettings(HttpClient client) =>
        await ReadJson(await client.GetAsync("/api/v1/settings", TestContext.Current.CancellationToken));

    private static HttpClient Client(WebApplicationFactory<Program> host) =>
        host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });

    private static async Task SignInAsync(HttpClient client) =>
        await client.GetAsync("/auth/login", TestContext.Current.CancellationToken);

    private static async Task<string> CsrfToken(HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/bootstrap", TestContext.Current.CancellationToken);
        var body = await ReadJson(response);
        return body.GetProperty("csrfToken").GetString()!;
    }

    private static async Task<HttpResponseMessage> Send(
        HttpClient client,
        HttpMethod method,
        string path,
        string token,
        object? body)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-CSRF-TOKEN", token);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<JsonElement> ReadJson(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
}
