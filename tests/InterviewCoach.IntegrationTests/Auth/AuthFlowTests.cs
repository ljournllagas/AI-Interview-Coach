using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InterviewCoach.Api.Auth;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace InterviewCoach.IntegrationTests.Auth;

[Collection("api")]
public sealed class AuthFlowTests(ApiFactory factory)
{
    private static readonly OpenIdConnectConfiguration GoogleConfiguration = new()
    {
        Issuer = "https://accounts.google.com",
        AuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth",
        TokenEndpoint = "https://oauth2.googleapis.com/token",
    };

    [Fact]
    public async Task Allowed_sign_in_sets_host_cookie_and_audits()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);

        var response = await client.GetAsync("/auth/login", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var cookie = Cookie(response);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", cookie, StringComparison.OrdinalIgnoreCase);

        await using var db = factory.CreateDbContext();
        Assert.True(await db.AuditEvents.AnyAsync(
            auditEvent => auditEvent.EventType == "auth.sign_in",
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Unknown_verified_account_registers_and_signs_in()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/auth/login");
        request.Headers.Add("X-Test-Email", "someone-else@example.test");

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("http://localhost:3000/", response.Headers.Location!.ToString());
        Assert.True(response.Headers.TryGetValues("Set-Cookie", out var cookies)
            && cookies.Any(value => value.StartsWith("__Host-interviewcoach=", StringComparison.Ordinal)));

        await using var db = factory.CreateDbContext();
        Assert.True(await db.Users.AnyAsync(
            user => user.Email == "someone-else@example.test" && !user.IsLegacyOwner,
            TestContext.Current.CancellationToken));
        Assert.True(await db.AuditEvents.AnyAsync(
            auditEvent => auditEvent.EventType == "auth.sign_in",
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Me_returns_email()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        await client.GetAsync("/auth/login", TestContext.Current.CancellationToken);

        var response = await client.GetAsync("/auth/me", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal("owner@example.test", body.GetProperty("email").GetString());
    }

    [Fact]
    public async Task Me_without_cookie_is_401()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);

        var response = await client.GetAsync("/auth/me", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task Expired_cookie_is_401()
    {
        var clock = new ManualTimeProvider(DateTimeOffset.Parse("2026-12-10T00:00:00Z", CultureInfo.InvariantCulture));
        using var host = factory
            .WithConfig()
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddSingleton<TimeProvider>(clock)));
        using var client = Client(host);

        Assert.Equal(
            HttpStatusCode.Redirect,
            (await client.GetAsync("/auth/login", TestContext.Current.CancellationToken)).StatusCode);

        clock.Now = clock.Now.AddDays(31);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.GetAsync("/auth/me", TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public void Sliding_expiry_defaults_7_days_absolute_30()
    {
        using var host = factory.WithConfig();
        var cookie = host.Services
            .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(AuthSetup.CookieScheme);

        Assert.True(cookie.SlidingExpiration);
        Assert.Equal(TimeSpan.FromDays(7), cookie.ExpireTimeSpan);

        var missing = new ConfigurationBuilder().Build();
        Assert.Equal(TimeSpan.FromDays(7), AuthSetup.SlidingExpiration(missing));
        Assert.Equal(TimeSpan.FromDays(30), AuthSetup.AbsoluteExpiration(missing));
    }

    [Fact]
    public async Task Logout_clears_cookie_and_redirects_signin()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);
        await client.GetAsync("/auth/login", TestContext.Current.CancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/auth/logout");
        request.Headers.Add("X-CSRF-TOKEN", await CsrfToken(client));

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("http://localhost:3000/signin", response.Headers.Location!.ToString());
        Assert.Contains("expires=Thu, 01 Jan 1970", Cookie(response), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Oidc_remote_failure_redirects_signin_with_error()
    {
        using var host = GoogleHost(factory.WithConfig(("TestAuth:Enabled", "false")));
        using var client = Client(host);

        var response = await client.GetAsync(
            "/auth/signin-google?error=access_denied&state=bad",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("http://localhost:3000/signin?error=1", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Login_return_url_is_sanitized()
    {
        using var host = factory.WithConfig();
        using var client = Client(host);

        var response = await client.GetAsync(
            "/auth/login?returnUrl=//evil.com",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("http://localhost:3000/", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Test_handler_absent_in_production()
    {
        using var host = factory
            .WithConfig()
            .WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        var schemes = host.Services.GetRequiredService<IAuthenticationSchemeProvider>();

        Assert.Null(await schemes.GetSchemeAsync(TestAuthHandler.SchemeName));
    }

    private static HttpClient Client(WebApplicationFactory<Program> host) =>
        host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });

    private static string Cookie(HttpResponseMessage response) =>
        response.Headers.GetValues("Set-Cookie")
            .Single(value => value.StartsWith("__Host-interviewcoach=", StringComparison.Ordinal));

    private static async Task<string> CsrfToken(HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/bootstrap", TestContext.Current.CancellationToken);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        return body.GetProperty("csrfToken").GetString()!;
    }

    private WebApplicationFactory<Program> GoogleHost(WebApplicationFactory<Program> host) =>
        host.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.PostConfigure<OpenIdConnectOptions>(AuthSetup.GoogleScheme, options =>
            {
                options.Configuration = GoogleConfiguration;
                options.ConfigurationManager =
                    new StaticConfigurationManager<OpenIdConnectConfiguration>(GoogleConfiguration);
            })));
}

internal sealed class ManualTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}
