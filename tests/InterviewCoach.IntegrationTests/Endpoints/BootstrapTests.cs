using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Endpoints;

[Collection("api")]
public sealed class BootstrapTests(ApiFactory factory)
{
    [Fact]
    public async Task Returns_version_completeness_consent()
    {
        await ResetProfileAsync();
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);
        var token = await CsrfToken(client);

        var empty = await GetBootstrap(client);
        Assert.Equal("dev", empty.GetProperty("appVersion").GetString());
        Assert.False(empty.GetProperty("profileComplete").GetBoolean());
        Assert.Equal("2026-12-22-grounded-explainer", empty.GetProperty("consentVersion").GetString());
        Assert.False(string.IsNullOrEmpty(empty.GetProperty("csrfToken").GetString()));
        Assert.True(new[] { "never", "current", "outdated", "withdrawn" }
            .Contains(empty.GetProperty("aiConsentState").GetString()));

        await PutProfile(client, token, new { displayName = "Test Developer" });
        Assert.False((await GetBootstrap(client)).GetProperty("profileComplete").GetBoolean());

        await PutProfile(client, token, new { displayName = "Test Developer", currentRole = "Engineer" });
        Assert.True((await GetBootstrap(client)).GetProperty("profileComplete").GetBoolean());
    }

    [Fact]
    public async Task Returns_seen_state_and_account_creation_time()
    {
        var createdAt = await ResetSeenStateAsync();
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);
        var token = await CsrfToken(client);

        var before = await GetBootstrap(client);
        Assert.False(before.GetProperty("tourSeen").GetBoolean());
        Assert.Equal(JsonValueKind.Null, before.GetProperty("whatsNewSeenId").ValueKind);
        Assert.Equal(createdAt, before.GetProperty("accountCreatedAt").GetDateTimeOffset());

        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/v1/settings");
        request.Headers.Add("X-CSRF-TOKEN", token);
        request.Content = JsonContent.Create(new { tourSeen = true, whatsNewSeenId = "2026-12-product-tour" });
        var put = await client.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        var after = await GetBootstrap(client);
        Assert.True(after.GetProperty("tourSeen").GetBoolean());
        Assert.Equal("2026-12-product-tour", after.GetProperty("whatsNewSeenId").GetString());
        await ResetSeenStateAsync();
    }

    private async Task<DateTimeOffset> ResetSeenStateAsync()
    {
        await using var db = factory.CreateDbContext();
        var settings = await db.AppSettings.SingleAsync(TestContext.Current.CancellationToken);
        settings.TourSeenAt = null;
        settings.WhatsNewSeenId = null;
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return (await db.Users.SingleAsync(
            user => user.Id == settings.UserId, TestContext.Current.CancellationToken)).CreatedAt;
    }

    private async Task ResetProfileAsync()
    {
        await using var db = factory.CreateDbContext();
        var profile = await db.DeveloperProfiles.SingleAsync(TestContext.Current.CancellationToken);
        profile.DisplayName = null;
        profile.CurrentRole = null;
        profile.YearsExperience = null;
        profile.DefaultTargetLevel = null;
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<JsonElement> GetBootstrap(HttpClient client) =>
        await ReadJson(await client.GetAsync("/api/v1/bootstrap", TestContext.Current.CancellationToken));

    private static async Task PutProfile(HttpClient client, string token, object body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/v1/developer-profile");
        request.Headers.Add("X-CSRF-TOKEN", token);
        request.Content = JsonContent.Create(body);
        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static HttpClient Client(WebApplicationFactory<Program> host) =>
        host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });

    private static async Task SignInAsync(HttpClient client) =>
        await SendLoginAsync(client);

    private static async Task SendLoginAsync(HttpClient client)
    {
        using var login = new HttpRequestMessage(HttpMethod.Get, "/auth/login");
        login.Headers.Add("X-Test-Skip-Onboarding", "true");
        await client.SendAsync(login, TestContext.Current.CancellationToken);
    }
    private static async Task<string> CsrfToken(HttpClient client) =>
        (await GetBootstrap(client)).GetProperty("csrfToken").GetString()!;

    private static async Task<JsonElement> ReadJson(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
}



