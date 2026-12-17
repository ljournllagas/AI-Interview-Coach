using System.Net;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace InterviewCoach.IntegrationTests.Security;

[Collection("api")]
public sealed class OriginLockTests(ApiFactory factory)
{
    [Theory]
    [InlineData(null, HttpStatusCode.Forbidden)]
    [InlineData("wrong", HttpStatusCode.Forbidden)]
    [InlineData("s3cret", HttpStatusCode.OK)]
    public async Task Requests_need_the_origin_header(string? header, HttpStatusCode expected)
    {
        using var host = factory.WithConfig(("Origin:SharedSecret", "s3cret"));
        using var response = await SendAsync(host, "/health/live", header);

        Assert.Equal(expected, response.StatusCode);
        if (expected == HttpStatusCode.Forbidden)
        {
            Assert.Empty(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        }
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Forbidden)]
    [InlineData("wrong", HttpStatusCode.Forbidden)]
    [InlineData("s3cret", HttpStatusCode.Unauthorized)]
    public async Task Bootstrap_requires_the_origin_header_before_authentication(
        string? header, HttpStatusCode expected)
    {
        using var host = factory.WithConfig(("Origin:SharedSecret", "s3cret"));
        using var response = await SendAsync(host, "/api/v1/bootstrap", header);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Auth_endpoints_are_locked_too()
    {
        using var host = factory.WithConfig(("Origin:SharedSecret", "s3cret"));
        using var response = await SendAsync(host, "/auth/login", header: null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("s3cret")]
    public async Task Production_with_empty_secret_fails_closed(string? header)
    {
        using var host = factory
            .WithConfig(("Origin:SharedSecret", ""))
            .WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        using var response = await SendAsync(host, "/health/live", header);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task No_secret_outside_production_skips_the_check()
    {
        using var response = await SendAsync(factory, "/health/live", header: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<HttpResponseMessage> SendAsync(
        WebApplicationFactory<Program> host, string path, string? header)
    {
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (header is not null)
        {
            request.Headers.Add("X-Origin-Auth", header);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
