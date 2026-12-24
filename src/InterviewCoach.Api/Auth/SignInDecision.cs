using InterviewCoach.Application.Auth;
using InterviewCoach.Infrastructure.Users;

namespace InterviewCoach.Api.Auth;

public static class SignInDecision
{
    public const string IssuedAtClaim = "issued_at";

    public const string UserIdClaim = "user_id";

    public static Task<SignInAccount?> ApplyAsync(
        HttpContext ctx,
        string? email,
        bool emailVerified,
        string? googleSubject,
        string? googleName,
        CancellationToken ct) =>
        ctx.RequestServices.GetRequiredService<UserAccountService>().SignInAsync(
            email,
            googleSubject,
            emailVerified,
            googleName,
            ct);
}
