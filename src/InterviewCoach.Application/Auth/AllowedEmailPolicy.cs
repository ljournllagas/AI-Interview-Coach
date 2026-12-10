namespace InterviewCoach.Application.Auth;

public static class AllowedEmailPolicy
{
    public static bool IsAllowed(string? email, bool emailVerified, string allowedEmail)
    {
        if (!emailVerified || email is null)
        {
            return false;
        }

        return string.Equals(
            email.Trim().ToLowerInvariant(),
            allowedEmail.Trim().ToLowerInvariant(),
            StringComparison.Ordinal);
    }
}
