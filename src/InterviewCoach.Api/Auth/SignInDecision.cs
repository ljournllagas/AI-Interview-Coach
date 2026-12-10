using InterviewCoach.Application.Audit;
using InterviewCoach.Application.Auth;

namespace InterviewCoach.Api.Auth;

public static class SignInDecision
{
    public const string IssuedAtClaim = "issued_at";

    public static async Task<bool> ApplyAsync(
        HttpContext ctx,
        string? email,
        bool emailVerified,
        CancellationToken ct)
    {
        var allowedEmail = ctx.RequestServices.GetRequiredService<IConfiguration>()["AllowedGoogleEmail"] ?? string.Empty;
        var allowed = AllowedEmailPolicy.IsAllowed(email, emailVerified, allowedEmail);

        // The email itself stays out of the audit metadata: it is personal data (R33).
        await ctx.RequestServices.GetRequiredService<IAuditLog>().RecordAsync(
            allowed ? "auth.sign_in" : "auth.sign_in_denied",
            allowed ? null : new Dictionary<string, string> { ["reason"] = Reason(emailVerified) },
            ct);

        return allowed;
    }

    private static string Reason(bool emailVerified) => emailVerified ? "not_allowed" : "unverified";
}
