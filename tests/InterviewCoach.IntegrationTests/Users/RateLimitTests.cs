using System.Net;
using System.Text.Json;
using InterviewCoach.IntegrationTests.Infrastructure;

namespace InterviewCoach.IntegrationTests.Users;

[Collection("api")]
public sealed class RateLimitTests(ApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Auth_login_is_rate_limited_per_ip_with_problem_details_and_retry_after()
    {
        using var host = factory.WithConfig(
            ("RateLimiting:Auth:PermitLimit", "2"),
            ("RateLimiting:Auth:WindowSeconds", "300"));
        using var client = host.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });

        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/auth/login");
            request.Headers.Add("X-Test-Email", "rate-limit-auth@example.test");
            request.Headers.Add("CF-Connecting-IP", "203.0.113.10");
            var response = await client.SendAsync(request, Ct);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        }

        using var limitedRequest = new HttpRequestMessage(HttpMethod.Get, "/auth/login");
        limitedRequest.Headers.Add("X-Test-Email", "rate-limit-auth@example.test");
        limitedRequest.Headers.Add("CF-Connecting-IP", "203.0.113.10");
        var limited = await client.SendAsync(limitedRequest, Ct);

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.Contains("Retry-After"));
        var problem = await ApiClient.ReadJson(limited);
        Assert.Equal("RATE_LIMITED", problem.GetProperty("code").GetString());
        Assert.Contains("Too many requests", problem.GetProperty("detail").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Gemini_key_mutations_are_rate_limited_per_user_and_do_not_change_the_key()
    {
        using var host = factory.WithGeminiTestBoundary(
            new FakeGeminiHttpHandler(),
            new FakeGeminiKeyVerifier(),
            ("RateLimiting:GeminiKey:PermitLimit", "1"),
            ("RateLimiting:GeminiKey:IpPermitLimit", "10000"));
        var (client, token) = await ApiClient.SignedInAsync(host, email: "rate-limit-key@example.test");

        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(client, HttpMethod.Put, "/api/v1/settings/gemini-key", token,
            new { apiKey = "AIza-limit-first-1111" })).StatusCode);
        var second = await ApiClient.SendAsync(client, HttpMethod.Put, "/api/v1/settings/gemini-key", token,
            new { apiKey = "AIza-limit-second-2222" });

        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.True(second.Headers.Contains("Retry-After"));
        Assert.Equal("RATE_LIMITED", (await ApiClient.ReadJson(second)).GetProperty("code").GetString());
        var metadata = await ApiClient.ReadJson(await client.GetAsync("/api/v1/settings/gemini-key", Ct));
        Assert.Equal("••••••••1111", metadata.GetProperty("maskedKey").GetString());
    }

    [Fact]
    public async Task Account_export_is_rate_limited_per_user()
    {
        using var host = factory.WithConfig(
            ("RateLimiting:Account:PermitLimit", "1"),
            ("RateLimiting:Account:WindowSeconds", "3600"));
        var (client, _) = await ApiClient.SignedInAsync(host, email: "rate-limit-account@example.test");

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/account/export", Ct)).StatusCode);
        var limited = await client.GetAsync("/api/v1/account/export", Ct);

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.Contains("Retry-After"));
        Assert.Equal("RATE_LIMITED", (await ApiClient.ReadJson(limited)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Authenticated_fallback_limiter_rejects_excess_api_requests()
    {
        using var host = factory.WithConfig(
            ("RateLimiting:Fallback:PermitLimit", "2"),
            ("RateLimiting:Fallback:WindowSeconds", "60"));
        var (client, _) = await ApiClient.SignedInAsync(host, email: "rate-limit-fallback@example.test");

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/interviews", Ct)).StatusCode);
        var limited = await client.GetAsync("/api/v1/interviews", Ct);

        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal("RATE_LIMITED", (await ApiClient.ReadJson(limited)).GetProperty("code").GetString());
    }
}
