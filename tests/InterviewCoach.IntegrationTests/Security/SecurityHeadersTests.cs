using System.Net;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace InterviewCoach.IntegrationTests.Security;

[Collection("api")]
public sealed class SecurityHeadersTests(ApiFactory factory)
{
    [Fact]
    public async Task Health_response_has_security_headers_and_no_hsts()
    {
        using var host = factory.WithConfig();
        using var response = await SendAsync(host, "/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertSecurityHeaders(response, includeHsts: false);
    }

    [Fact]
    public async Task Unauthorized_bootstrap_response_has_security_headers_and_no_hsts()
    {
        using var host = factory.WithConfig();
        using var response = await SendAsync(host, "/api/v1/bootstrap");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        AssertSecurityHeaders(response, includeHsts: false);
    }

    [Fact]
    public async Task Origin_locked_response_has_security_headers_and_no_hsts()
    {
        using var host = factory.WithConfig(("Origin:SharedSecret", "s3cret"));
        using var response = await SendAsync(host, "/api/v1/bootstrap");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        AssertSecurityHeaders(response, includeHsts: false);
    }

    private static void AssertSecurityHeaders(HttpResponseMessage response, bool includeHsts)
    {
        AssertHeader(response, "X-Content-Type-Options", "nosniff");
        AssertHeader(response, "X-Frame-Options", "DENY");
        AssertHeader(response, "Referrer-Policy", "no-referrer");
        AssertHeader(response, "Permissions-Policy", "camera=(), microphone=(), geolocation=()");
        AssertHeader(response, "Content-Security-Policy", "default-src 'none'; frame-ancestors 'none'");
        if (includeHsts)
        {
            AssertHeader(response, "Strict-Transport-Security", "max-age=31536000; includeSubDomains");
        }
        else
        {
            Assert.False(response.Headers.Contains("Strict-Transport-Security"));
        }
    }

    private static void AssertHeader(HttpResponseMessage response, string name, string expected)
    {
        Assert.True(response.Headers.TryGetValues(name, out var values), $"Missing header {name}");
        Assert.Equal(expected, Assert.Single(values));
    }

    private static async Task<HttpResponseMessage> SendAsync(
        WebApplicationFactory<Program> host, string path)
    {
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        using var request = new HttpRequestMessage(HttpMethod.Get, path);

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
