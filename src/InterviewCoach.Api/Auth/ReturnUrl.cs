namespace InterviewCoach.Api.Auth;

public static class ReturnUrl
{
    public static string Sanitize(string? value) =>
        value is not null && IsLocalPath(value) && IsLocalPath(Uri.UnescapeDataString(value)) ? value : "/";

    private static bool IsLocalPath(string value) =>
        value is { Length: > 0 }
        && value[0] == '/'
        && (value.Length == 1 || (value[1] != '/' && value[1] != '\\'));
}
