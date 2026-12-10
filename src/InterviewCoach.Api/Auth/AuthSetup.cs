using System.Globalization;
using System.Security.Claims;
using InterviewCoach.Application.Auth;
using InterviewCoach.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace InterviewCoach.Api.Auth;

public static class AuthSetup
{
    public const string CookieScheme = "Cookies";
    public const string GoogleScheme = "Google";

    private const string GoogleAuthority = "https://accounts.google.com";
    private const string CallbackPath = "/auth/signin-google";

    public static IServiceCollection AddAuth(this IServiceCollection services, IConfiguration configuration)
    {
        var publicOrigin = PublicOrigin(configuration);

        services.AddKeyRing(configuration);

        // Register the auth services unconditionally (UseAuthentication needs them), but leave
        // the schemes unregistered without a Google client id: the OIDC handler fails option
        // validation on every request when it is missing, which would take /health/live down.
        // Readiness reports the missing required config instead (R34).
        var auth = services.AddAuthentication(options =>
        {
            options.DefaultScheme = CookieScheme;
            options.DefaultSignInScheme = CookieScheme;
            options.DefaultChallengeScheme = CookieScheme;
        });

        if (string.IsNullOrWhiteSpace(configuration["Google:ClientId"]))
        {
            return services;
        }

        auth.AddCookie(CookieScheme, options =>
        {
            options.Cookie.Name = "__Host-interviewcoach";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.Path = "/";

            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
        })
        .AddOpenIdConnect(GoogleScheme, options =>
        {
            options.Authority = GoogleAuthority;
            options.ClientId = configuration["Google:ClientId"] ?? string.Empty;
            options.ClientSecret = configuration["Google:ClientSecret"] ?? string.Empty;
            options.ResponseType = "code";
            options.UsePkce = true;
            options.ResponseMode = "query";
            options.Scope.Clear();
            options.Scope.Add("openid");
            options.Scope.Add("email");
            options.CallbackPath = CallbackPath;

            // The Container reaches this app over plain http behind the Worker; the callback is a
            // top-level GET with response_mode=query, so temp cookies must be Secure and Lax anyway.
            options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.Always;
            options.CorrelationCookie.SameSite = SameSiteMode.Lax;
            options.NonceCookie.SecurePolicy = CookieSecurePolicy.Always;
            options.NonceCookie.SameSite = SameSiteMode.Lax;

            options.Events.OnRedirectToIdentityProvider = context =>
            {
                // The framework omits response_mode when it is the default for response_type=code;
                // the plan pins it explicitly in the authorization request.
                context.ProtocolMessage.ResponseMode = OpenIdConnectResponseMode.Query;
                context.ProtocolMessage.RedirectUri = $"{publicOrigin}{CallbackPath}";
                return Task.CompletedTask;
            };

            options.Events.OnTokenValidated = context =>
            {
                var email = context.Principal?.FindFirst("email")?.Value;
                var emailVerified =
                    bool.TryParse(context.Principal?.FindFirst("email_verified")?.Value, out var verified)
                    && verified;

                if (!AllowedEmailPolicy.IsAllowed(email, emailVerified, configuration["AllowedGoogleEmail"] ?? string.Empty))
                {
                    context.HandleResponse();
                    context.Response.Redirect($"{publicOrigin}/private");
                    return Task.CompletedTask;
                }

                if (context.Principal?.Identity is ClaimsIdentity identity)
                {
                    identity.AddClaim(new Claim(
                        "issued_at",
                        DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture)));
                }

                return Task.CompletedTask;
            };
        });

        return services;
    }

    public static string PublicOrigin(IConfiguration configuration) =>
        (configuration["App:PublicOrigin"] ?? string.Empty).TrimEnd('/');
}
