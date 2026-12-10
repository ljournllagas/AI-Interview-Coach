using System.Net;
using InterviewCoach.Api.Auth;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace InterviewCoach.IntegrationTests.Security;

[Collection("api")]
public sealed class RateLimitTests(ApiFactory factory)
{
    private static readonly OpenIdConnectConfiguration GoogleConfiguration = new()
    {
        Issuer = "https://accounts.google.com",
        AuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth",
        TokenEndpoint = "https://oauth2.googleapis.com/token",
    };

    [Fact]
    public async Task Sign_in_limited_per_ip_me_not_limited()
    {
        using var host = factory.WithConfig(("RateLimiting:SignInPerMinute", "2"));
        using var client = Client(host);

        Assert.Equal(HttpStatusCode.Redirect, await GetAsync(client, "/auth/login"));
        Assert.Equal(HttpStatusCode.Redirect, await GetAsync(client, "/auth/login"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await GetAsync(client, "/auth/login"));

        using var anonymous = Client(host, handleCookies: false);
        for (var call = 0; call < 5; call++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(anonymous, "/auth/me"));
        }
    }

    [Fact]
    public async Task Callback_limited_per_ip()
    {
        using var host = GoogleHost(factory.WithConfig(
            ("RateLimiting:SignInPerMinute", "2"),
            ("TestAuth:Enabled", "false")));
        using var client = Client(host);

        Assert.Equal(HttpStatusCode.Redirect, await GetAsync(client, "/auth/signin-google?state=bad"));
        Assert.Equal(HttpStatusCode.Redirect, await GetAsync(client, "/auth/signin-google?state=bad"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await GetAsync(client, "/auth/signin-google?state=bad"));
    }

    [Fact]
    public async Task Limits_partitioned_by_cf_connecting_ip()
    {
        using var host = factory.WithConfig(
            ("RateLimiting:SignInPerMinute", "2"),
            ("ForwardedHeaders:TrustCfConnectingIp", "true"));
        using var client = Client(host);

        Assert.Equal(HttpStatusCode.Redirect, await GetAsync(client, "/auth/login", "203.0.113.1"));
        Assert.Equal(HttpStatusCode.Redirect, await GetAsync(client, "/auth/login", "203.0.113.1"));
        Assert.Equal(HttpStatusCode.Redirect, await GetAsync(client, "/auth/login", "203.0.113.2"));
    }

    private static async Task<HttpStatusCode> GetAsync(HttpClient client, string path, string? cfConnectingIp = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (cfConnectingIp is not null)
        {
            request.Headers.Add("CF-Connecting-IP", cfConnectingIp);
        }

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        return response.StatusCode;
    }

    private static HttpClient Client(WebApplicationFactory<Program> host, bool handleCookies = true) =>
        host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = handleCookies,
        });

    private static WebApplicationFactory<Program> GoogleHost(WebApplicationFactory<Program> host) =>
        host.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.PostConfigure<OpenIdConnectOptions>(AuthSetup.GoogleScheme, options =>
            {
                options.Configuration = GoogleConfiguration;
                options.ConfigurationManager =
                    new StaticConfigurationManager<OpenIdConnectConfiguration>(GoogleConfiguration);
            })));
}
