using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace InterviewCoach.IntegrationTests.Security;

[Collection("api")]
public sealed class OwaspTests(ApiFactory factory)
{
    [Theory]
    [InlineData("/health/live")]
    [InlineData("/api/v1/bootstrap")]
    public async Task Cross_origin_get_has_no_allow_origin_header(string path)
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("Origin", "https://evil.example");

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/api/v1/bootstrap")]
    [InlineData("/api/v1/settings")]
    public async Task Cross_origin_preflight_is_not_granted(string path)
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        using var request = new HttpRequestMessage(HttpMethod.Options, path);
        request.Headers.Add("Origin", "https://evil.example");
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type, x-csrf-token");

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.False(response.Headers.Contains("Access-Control-Allow-Methods"));
    }

    private static HttpClient Client(WebApplicationFactory<Program> host) =>
        host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
}
