using System.Net;
using System.Web;
using InterviewCoach.Api.Auth;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace InterviewCoach.IntegrationTests.Auth;

[Collection("api")]
public sealed class LoginChallengeTests(ApiFactory factory)
{
    private static readonly OpenIdConnectConfiguration GoogleConfiguration = new()
    {
        Issuer = "https://accounts.google.com",
        AuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth",
        TokenEndpoint = "https://oauth2.googleapis.com/token",
    };

    [Fact]
    public async Task Login_redirects_to_google_with_public_origin_callback()
    {
        using var host = GoogleHost();
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/auth/login", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!.ToString();
        Assert.StartsWith(GoogleConfiguration.AuthorizationEndpoint, location, StringComparison.Ordinal);

        var query = HttpUtility.ParseQueryString(new Uri(location).Query);
        Assert.Equal("https://x.workers.dev/auth/signin-google", query["redirect_uri"]);
        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.Equal("query", query["response_mode"]);
        Assert.Equal("select_account", query["prompt"]);
        Assert.False(string.IsNullOrEmpty(query["nonce"]));
        Assert.False(string.IsNullOrEmpty(query["state"]));
    }

    [Fact]
    public async Task Oidc_temp_cookies_are_secure_lax()
    {
        using var host = GoogleHost();
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/auth/login", TestContext.Current.CancellationToken);
        var cookies = response.Headers.GetValues("Set-Cookie").ToArray();

        var correlation = cookies.Single(c => c.StartsWith(".AspNetCore.Correlation.", StringComparison.Ordinal));
        Assert.Contains("secure", correlation, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", correlation, StringComparison.OrdinalIgnoreCase);

        var nonce = cookies.Single(c => c.StartsWith(".AspNetCore.OpenIdConnect.Nonce.", StringComparison.Ordinal));
        Assert.Contains("secure", nonce, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", nonce, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Google_claims_keep_their_jwt_names()
    {
        // The sign-in check reads "email" and "email_verified"; the default claim mapping renames
        // "email" to ClaimTypes.Email, which denied every real sign-in as not_allowed.
        using var host = GoogleHost();
        var options = host.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(AuthSetup.GoogleScheme);

        Assert.False(options.MapInboundClaims);
    }

    [Fact]
    public async Task Me_is_401_when_signed_out()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/auth/me", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    private WebApplicationFactory<Program> GoogleHost() =>
        factory
            .WithConfig(("App:PublicOrigin", "https://x.workers.dev"), ("TestAuth:Enabled", "false"))
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.PostConfigure<OpenIdConnectOptions>(AuthSetup.GoogleScheme, options =>
                {
                    options.Configuration = GoogleConfiguration;
                    options.ConfigurationManager =
                        new StaticConfigurationManager<OpenIdConnectConfiguration>(GoogleConfiguration);
                })));
}

