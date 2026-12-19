namespace InterviewCoach.Application.Auth;

public static class LegacyOwnerPolicy
{
    public static bool Matches(string? email, string? allowedEmail)
    {
        var normalizedEmail = Normalize(email);
        var normalizedAllowed = Normalize(allowedEmail);
        return normalizedEmail.Length > 0
            && normalizedAllowed.Length > 0
            && string.Equals(normalizedEmail, normalizedAllowed, StringComparison.Ordinal);
    }

    public static string Normalize(string? email) => email?.Trim().ToLowerInvariant() ?? string.Empty;
}
