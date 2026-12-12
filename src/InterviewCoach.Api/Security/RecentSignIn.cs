using System.Globalization;
using InterviewCoach.Api.Auth;
using InterviewCoach.Api.Errors;
using InterviewCoach.Application.Deletion;

namespace InterviewCoach.Api.Security;

// R8: a deletion needs a sign-in from the last 15 minutes, not just a confirmation.
public static class RecentSignIn
{
    private static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(15);

    public sealed class Filter(TimeProvider clock) : IEndpointFilter
    {
        public async ValueTask<object?> InvokeAsync(
            EndpointFilterInvocationContext context,
            EndpointFilterDelegate next)
        {
            var issuedAt = context.HttpContext.User.FindFirst(SignInDecision.IssuedAtClaim)?.Value;
            if (!IsRecent(issuedAt, clock.GetUtcNow()))
            {
                var error = DeletionErrors.ReauthRequired;
                return ProblemMapping.Problem(error.Status, error.Code, error.Detail);
            }

            return await next(context);
        }
    }

    public static bool IsRecent(string? issuedAtClaim, DateTimeOffset now) =>
        DateTimeOffset.TryParse(
            issuedAtClaim, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var issuedAt)
        && now - issuedAt <= MaxAge;
}
