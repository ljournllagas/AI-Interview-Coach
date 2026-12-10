namespace InterviewCoach.Application.DeveloperProfiles;

public sealed record DeveloperProfileView(
    string? DisplayName,
    string? CurrentRole,
    decimal? YearsExperience,
    string? DefaultCareerProfileKey,
    string? DefaultTargetLevel);

public sealed record DeveloperProfileInput(
    string? DisplayName,
    string? CurrentRole,
    decimal? YearsExperience,
    string? DefaultCareerProfileKey,
    string? DefaultTargetLevel)
{
    private static readonly HashSet<string> TargetLevels =
        ["junior", "mid", "senior", "architect", "ai_assessed"];

    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();

        if (DisplayName?.Length > 120)
        {
            errors["displayName"] = ["Display name must be 120 characters or fewer."];
        }

        if (CurrentRole?.Length > 160)
        {
            errors["currentRole"] = ["Current role must be 160 characters or fewer."];
        }

        if (YearsExperience is { } years
            && (years < 0 || years > 60 || decimal.Truncate(years * 10) != years * 10))
        {
            errors["yearsExperience"] =
                ["Years of experience must be between 0 and 60 with at most one decimal place."];
        }

        if (DefaultCareerProfileKey?.Length > 80)
        {
            errors["defaultCareerProfileKey"] = ["Career Profile key must be 80 characters or fewer."];
        }

        if (DefaultTargetLevel is { } level && !TargetLevels.Contains(level))
        {
            errors["defaultTargetLevel"] =
                ["Target level must be junior, mid, senior, architect or ai_assessed."];
        }

        return errors;
    }
}
