using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Endpoints;

[Collection("api")]
public sealed class SettingsTests(ApiFactory factory)
{
    [Fact]
    public async Task Theme_round_trips()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);
        var token = await CsrfToken(client);

        var put = await Send(client, HttpMethod.Put, "/api/v1/settings", token, new { theme = "dark" });

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var get = await client.GetAsync("/api/v1/settings", TestContext.Current.CancellationToken);
        var body = await ReadJson(get);
        Assert.Equal("dark", body.GetProperty("theme").GetString());
    }

    [Fact]
    public async Task Invalid_theme_is_400()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);
        var token = await CsrfToken(client);

        var response = await Send(client, HttpMethod.Put, "/api/v1/settings", token, new { theme = "blue" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJson(response);
        Assert.True(body.GetProperty("errors").TryGetProperty("theme", out _));
    }

    [Fact]
    public async Task Put_without_token_is_400()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);
        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/v1/settings");
        request.Content = JsonContent.Create(new { theme = "dark" });

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("""{"tourSeen":false}""", "tourSeen")]
    [InlineData("""{"tourSeen":null}""", "tourSeen")]
    [InlineData("""{"tourSeen":"true"}""", "tourSeen")]
    [InlineData("""{"whatsNewSeenId":null}""", "whatsNewSeenId")]
    [InlineData("""{"whatsNewSeenId":7}""", "whatsNewSeenId")]
    [InlineData("""{"whatsNewSeenId":""}""", "whatsNewSeenId")]
    [InlineData("""{"whatsNewSeenId":"Has-Capitals"}""", "whatsNewSeenId")]
    [InlineData("""{"whatsNewSeenId":"ends-with-newline\n"}""", "whatsNewSeenId")]
    [InlineData("""{"whatsNewSeenId":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"}""", "whatsNewSeenId")]
    [InlineData("""{"whatsNewSeenId":"é"}""", "whatsNewSeenId")]
    [InlineData("""{"whatsNewSeenId":"\ud800"}""", "whatsNewSeenId")]
    [InlineData("""{"theme":"\ud800"}""", "theme")]
    public async Task Invalid_seen_state_is_400(string json, string field)
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);
        var token = await CsrfToken(client);

        // Raw text: an invalid escape would not survive a parse and a second serialization.
        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/v1/settings");
        request.Headers.Add("X-CSRF-TOKEN", token);
        request.Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJson(response);
        Assert.True(body.GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task First_tour_seen_time_is_kept()
    {
        await SetSeenStateAsync(null, null);
        try
        {
            using var host = factory.WithConfig();
            using var client = Client(host);
            await SignInAsync(client);
            var token = await CsrfToken(client);

            var firstPut = await Send(client, HttpMethod.Put, "/api/v1/settings", token, new { tourSeen = true });
            var first = await TourSeenAtAsync();
            var secondPut = await Send(client, HttpMethod.Put, "/api/v1/settings", token, new { tourSeen = true });

            Assert.Equal(HttpStatusCode.OK, firstPut.StatusCode);
            Assert.Equal(HttpStatusCode.OK, secondPut.StatusCode);
            Assert.NotNull(first);
            Assert.Equal(first, await TourSeenAtAsync());
        }
        finally
        {
            await SetSeenStateAsync(null, null);
        }
    }

    [Fact]
    public async Task Longest_whats_new_id_is_accepted()
    {
        try
        {
            using var host = factory.WithConfig();
            using var client = Client(host);
            await SignInAsync(client);
            var token = await CsrfToken(client);

            var response = await Send(
                client, HttpMethod.Put, "/api/v1/settings", token, new { whatsNewSeenId = new string('a', 40) });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        finally
        {
            await SetSeenStateAsync(null, null);
        }
    }

    [Fact]
    public async Task Export_includes_tour_and_whats_new_state()
    {
        await SetSeenStateAsync(DateTimeOffset.UtcNow, "2026-12-product-tour");
        try
        {
            using var host = factory.WithConfig();
            using var client = Client(host);
            await SignInAsync(client);

            var export = await ReadJson(
                await client.GetAsync("/api/v1/account/export", TestContext.Current.CancellationToken));

            var settings = export.GetProperty("settings");
            Assert.Equal("2026-12-product-tour", settings.GetProperty("whatsNewSeenId").GetString());
            Assert.Equal(JsonValueKind.String, settings.GetProperty("tourSeenAt").ValueKind);
        }
        finally
        {
            await SetSeenStateAsync(null, null);
        }
    }

    private async Task<DateTimeOffset?> TourSeenAtAsync()
    {
        await using var db = factory.CreateDbContext();
        return (await db.AppSettings.SingleAsync(TestContext.Current.CancellationToken)).TourSeenAt;
    }

    private async Task SetSeenStateAsync(DateTimeOffset? tourSeenAt, string? whatsNewSeenId)
    {
        await using var db = factory.CreateDbContext();
        var settings = await db.AppSettings.SingleAsync(TestContext.Current.CancellationToken);
        settings.TourSeenAt = tourSeenAt;
        settings.WhatsNewSeenId = whatsNewSeenId;
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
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
        object body)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-CSRF-TOKEN", token);
        request.Content = JsonContent.Create(body);
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<JsonElement> ReadJson(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
}

