using System.Globalization;
using System.Security.Claims;
using InterviewCoach.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace InterviewCoach.Api.Auth;

public static class AuthSetup
{
    public const string CookieScheme = "Cookies";
    public const string GoogleScheme = "Google";

    private const string GoogleAuthority = "https://accounts.google.com";
    private const string CallbackPath = "/auth/signin-google";

    private const int DefaultSlidingDays = 7;
    private const int DefaultAbsoluteDays = 30;

    public static IServiceCollection AddAuth(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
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

            options.SlidingExpiration = true;
            options.ExpireTimeSpan = SlidingExpiration(configuration);

            options.Events.OnRedirectToLogin = Unauthorized;
            options.Events.OnRedirectToAccessDenied = Unauthorized;

            options.Events.OnValidatePrincipal = async context =>
            {
                // issued_at, not IssuedUtc: IssuedUtc moves forward on every sliding renewal (R15).
                var issuedAtValue = context.Principal?.FindFirst(SignInDecision.IssuedAtClaim)?.Value;
                var now = context.HttpContext.RequestServices.GetService<TimeProvider>()?.GetUtcNow()
                    ?? DateTimeOffset.UtcNow;
                var userIdValue = context.Principal?.FindFirst(SignInDecision.UserIdClaim)?.Value;
                var userExists = Guid.TryParse(userIdValue, out var userId)
                    && await context.HttpContext.RequestServices
                        .GetRequiredService<InterviewCoach.Infrastructure.Persistence.AppDbContext>()
                        .Users.AsNoTracking()
                        .AnyAsync(user => user.Id == userId, context.HttpContext.RequestAborted);

                if (!userExists
                    || !DateTimeOffset.TryParse(
                        issuedAtValue,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind,
                        out var issuedAt)
                    || now - issuedAt > AbsoluteExpiration(configuration))
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(CookieScheme);
                }
            };
        });

        if (TestAuthHandler.IsEnabled(configuration, environment))
        {
            auth.AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, null);
        }

        auth.AddOpenIdConnect(GoogleScheme, options =>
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
            options.Scope.Add("profile");
            options.CallbackPath = CallbackPath;
            // Keep Google's claim names: the sign-in check and /auth/me read "email", not ClaimTypes.Email.
            options.MapInboundClaims = false;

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
                // Without this, Google reuses the last account and offers no way to pick another.
                context.ProtocolMessage.Prompt = "select_account";
                context.ProtocolMessage.RedirectUri = $"{publicOrigin}{CallbackPath}";
                return Task.CompletedTask;
            };

            options.Events.OnTokenValidated = async context =>
            {
                var email = context.Principal?.FindFirst("email")?.Value;
                var emailVerified =
                    bool.TryParse(context.Principal?.FindFirst("email_verified")?.Value, out var verified)
                    && verified;
                var subject = context.Principal?.FindFirst("sub")?.Value;

                var account = await SignInDecision.ApplyAsync(
                    context.HttpContext,
                    email,
                    emailVerified,
                    subject,
                    context.Principal?.FindFirst("name")?.Value,
                    context.HttpContext.RequestAborted);
                if (account is null)
                {
                    context.HandleResponse();
                    context.Response.Redirect($"{publicOrigin}/signin?error=1");
                    return;
                }

                if (context.Principal?.Identity is ClaimsIdentity identity)
                {
                    // The profile scope adds these. The name is stored above, so the cookie does not carry them.
                    foreach (var claim in identity.FindAll(claim => claim.Type is "name" or "picture" or "given_name" or "family_name" or "profile" or "locale").ToList())
                    {
                        identity.RemoveClaim(claim);
                    }

                    var now = context.HttpContext.RequestServices.GetService<TimeProvider>()?.GetUtcNow()
                        ?? DateTimeOffset.UtcNow;
                    identity.AddClaim(new Claim(
                        SignInDecision.IssuedAtClaim,
                        now.ToString("O", CultureInfo.InvariantCulture)));
                    identity.AddClaim(new Claim(
                        SignInDecision.UserIdClaim,
                        account.UserId.ToString("D", CultureInfo.InvariantCulture)));
                }
            };

            options.Events.OnRemoteFailure = context =>
            {
                context.HandleResponse();
                context.Response.Redirect($"{publicOrigin}/signin?error=1");
                return Task.CompletedTask;
            };

            options.Events.OnAccessDenied = context =>
            {
                context.HandleResponse();
                context.Response.Redirect($"{publicOrigin}/signin?error=1");
                return Task.CompletedTask;
            };
        });

        return services;
    }

    public static string PublicOrigin(IConfiguration configuration) =>
        (configuration["App:PublicOrigin"] ?? string.Empty).TrimEnd('/');

    public static TimeSpan SlidingExpiration(IConfiguration configuration) =>
        TimeSpan.FromDays(Days(configuration["Authentication:SlidingExpirationDays"], DefaultSlidingDays));

    public static TimeSpan AbsoluteExpiration(IConfiguration configuration) =>
        TimeSpan.FromDays(Days(configuration["Authentication:AbsoluteExpirationDays"], DefaultAbsoluteDays));

    private static int Days(string? configured, int fallback) =>
        int.TryParse(configured, NumberStyles.Integer, CultureInfo.InvariantCulture, out var days) && days > 0
            ? days
            : fallback;

    private static Task Unauthorized(RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    }
}
