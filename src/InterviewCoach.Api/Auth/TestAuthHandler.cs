using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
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

        var publicOrigin = AuthSetup.PublicOrigin(configuration);

        if (!await SignInDecision.ApplyAsync(context, email, emailVerified: true, context.RequestAborted))
        {
            context.Response.Redirect($"{publicOrigin}/private");
            return;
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
            new Claim("email", email!),
            new Claim(SignInDecision.IssuedAtClaim, issuedAt.ToString("O", CultureInfo.InvariantCulture)),
        ], SchemeName));

        await context.SignInAsync(AuthSetup.CookieScheme, principal);
        context.Response.Redirect($"{publicOrigin}{ReturnUrl.Sanitize(properties.RedirectUri)}");
    }
}
