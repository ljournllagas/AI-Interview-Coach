using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using InterviewCoach.Infrastructure.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace InterviewCoach.Api.Auth;

// Stands in for Google in tests; registered only in the Testing environment (R39).
public sealed class TestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IConfiguration configuration)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";

    public static bool IsEnabled(IConfiguration configuration, IHostEnvironment environment) =>
        environment.IsEnvironment("Testing") && configuration.GetValue("TestAuth:Enabled", false);

    protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
        Task.FromResult(AuthenticateResult.NoResult());

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var context = Context;
        var email = context.Request.Headers["X-Test-Email"].ToString();
        if (string.IsNullOrWhiteSpace(email))
        {
            email = configuration["AllowedGoogleEmail"];
        }

        var subject = context.Request.Headers["X-Test-Google-Sub"].ToString();
        if (string.IsNullOrWhiteSpace(subject))
        {
            subject = "test-sub:" + (email ?? string.Empty).Trim().ToLowerInvariant();
        }

        var verifiedValue = context.Request.Headers["X-Test-Email-Verified"].ToString();
        var emailVerified = string.IsNullOrWhiteSpace(verifiedValue)
            || !string.Equals(verifiedValue, "false", StringComparison.OrdinalIgnoreCase);

        var publicOrigin = AuthSetup.PublicOrigin(configuration);
        var account = await SignInDecision.ApplyAsync(
            context, email, emailVerified, subject, context.Request.Headers["X-Test-Google-Name"].ToString(), context.RequestAborted);
        if (account is null)
        {
            context.Response.Redirect($"{publicOrigin}/signin?error=1");
            return;
        }

        if (string.Equals(
                context.Request.Headers["X-Test-Skip-Onboarding"].ToString(),
                "true",
                StringComparison.OrdinalIgnoreCase))
        {
            await context.RequestServices.GetRequiredService<UserAccountService>()
                .MarkOnboardingCompleteForTestsAsync(account.UserId, context.RequestAborted);
        }

        var issuedAt = DateTimeOffset.TryParse(
            context.Request.Headers["X-Test-Issued-At"].ToString(),
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out var requestedIssuedAt)
            ? requestedIssuedAt
            : context.RequestServices.GetService<TimeProvider>()?.GetUtcNow() ?? DateTimeOffset.UtcNow;
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("email", account.Email),
            new Claim(SignInDecision.UserIdClaim, account.UserId.ToString("D", CultureInfo.InvariantCulture)),
            new Claim(SignInDecision.IssuedAtClaim, issuedAt.ToString("O", CultureInfo.InvariantCulture)),
        ], SchemeName));

        await context.SignInAsync(AuthSetup.CookieScheme, principal);
        context.Response.Redirect($"{publicOrigin}{ReturnUrl.Sanitize(properties.RedirectUri)}");
    }
}
