using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Endpoints;

[Collection("api")]
public sealed class DeveloperProfileTests(ApiFactory factory)
{
    [Fact]
    public async Task Put_then_get_round_trips()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);
        var token = await CsrfToken(client);

        var put = await Send(
            client,
            HttpMethod.Put,
            "/api/v1/developer-profile",
            token,
            new
            {
                displayName = "Test Developer",
                currentRole = "Engineer",
                yearsExperience = 3.5m,
                defaultCareerProfileKey = "dotnet-backend-engineer",
                defaultTargetLevel = "senior",
            });

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        var get = await client.GetAsync("/api/v1/developer-profile", TestContext.Current.CancellationToken);
        var body = await ReadJson(get);
        Assert.Equal("Test Developer", body.GetProperty("displayName").GetString());
        Assert.Equal("Engineer", body.GetProperty("currentRole").GetString());
        Assert.Equal(3.5m, body.GetProperty("yearsExperience").GetDecimal());
        Assert.Equal("dotnet-backend-engineer", body.GetProperty("defaultCareerProfileKey").GetString());
        Assert.Equal("senior", body.GetProperty("defaultTargetLevel").GetString());
    }

    [Theory]
    [MemberData(nameof(InvalidInputs))]
    public async Task Validation_errors(object input, string field)
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);
        var token = await CsrfToken(client);

        var response = await Send(client, HttpMethod.Put, "/api/v1/developer-profile", token, input);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ReadJson(response);
        Assert.True(body.GetProperty("errors").TryGetProperty(field, out _));
    }

    public static TheoryData<object, string> InvalidInputs => new()
    {
        { new { displayName = new string('a', 121) }, "displayName" },
        { new { currentRole = new string('a', 161) }, "currentRole" },
        { new { yearsExperience = -1 }, "yearsExperience" },
        { new { yearsExperience = 60.5 }, "yearsExperience" },
        { new { yearsExperience = 3.25 }, "yearsExperience" },
        { new { defaultCareerProfileKey = new string('a', 81) }, "defaultCareerProfileKey" },
        { new { defaultTargetLevel = "expert" }, "defaultTargetLevel" },
    };

    [Fact]
    public async Task All_null_is_valid()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);
        var token = await CsrfToken(client);

        var put = await Send(client, HttpMethod.Put, "/api/v1/developer-profile", token, new { });

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var body = await ReadJson(put);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("displayName").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("currentRole").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("yearsExperience").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("defaultCareerProfileKey").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("defaultTargetLevel").ValueKind);
    }

    [Fact]
    public async Task Put_accepts_active_key()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);
        var token = await CsrfToken(client);

        var put = await Send(
            client,
            HttpMethod.Put,
            "/api/v1/developer-profile",
            token,
            new { defaultCareerProfileKey = "ai-engineer" });

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var body = await ReadJson(put);
        Assert.Equal("ai-engineer", body.GetProperty("defaultCareerProfileKey").GetString());

        await Send(client, HttpMethod.Put, "/api/v1/developer-profile", token, new { });
    }

    [Fact]
    public async Task Put_accepts_null_key()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);
        var token = await CsrfToken(client);

        var put = await Send(
            client,
            HttpMethod.Put,
            "/api/v1/developer-profile",
            token,
            new { defaultCareerProfileKey = (string?)null });

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
    }

    [Fact]
    public async Task Put_rejects_unknown_key()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);
        var token = await CsrfToken(client);

        var put = await Send(
            client,
            HttpMethod.Put,
            "/api/v1/developer-profile",
            token,
            new { defaultCareerProfileKey = "rust-engineer" });

        Assert.Equal(HttpStatusCode.BadRequest, put.StatusCode);
        var body = await ReadJson(put);
        Assert.Equal(
            "Choose a published Career Profile.",
            body.GetProperty("errors").GetProperty("defaultCareerProfileKey")[0].GetString());
    }

    [Fact]
    public async Task Put_accepts_unchanged_stored_key()
    {
        await SetStoredKeyAsync("legacy-key");
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);
        var token = await CsrfToken(client);

        var put = await Send(
            client,
            HttpMethod.Put,
            "/api/v1/developer-profile",
            token,
            new { displayName = "Legacy Saver", defaultCareerProfileKey = "legacy-key" });

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var body = await ReadJson(put);
        Assert.Equal("Legacy Saver", body.GetProperty("displayName").GetString());
        Assert.Equal("legacy-key", body.GetProperty("defaultCareerProfileKey").GetString());

        await Send(client, HttpMethod.Put, "/api/v1/developer-profile", token, new { });
    }

    [Fact]
    public async Task Put_rejects_changing_to_another_unknown_key()
    {
        await SetStoredKeyAsync("legacy-key");
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);
        var token = await CsrfToken(client);

        var put = await Send(
            client,
            HttpMethod.Put,
            "/api/v1/developer-profile",
            token,
            new { defaultCareerProfileKey = "other-key" });

        Assert.Equal(HttpStatusCode.BadRequest, put.StatusCode);
        var body = await ReadJson(put);
        Assert.True(body.GetProperty("errors").TryGetProperty("defaultCareerProfileKey", out _));

        await Send(client, HttpMethod.Put, "/api/v1/developer-profile", token, new { });
    }

    [Fact]
    public async Task Put_without_token_is_400()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        await SignInAsync(client);
        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/v1/developer-profile");
        request.Content = JsonContent.Create(new { displayName = "Test Developer" });

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private async Task SetStoredKeyAsync(string key)
    {
        await using var db = factory.CreateDbContext();
        var profile = await db.DeveloperProfiles.FirstAsync(TestContext.Current.CancellationToken);
        profile.DefaultCareerProfileKey = key;
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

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
