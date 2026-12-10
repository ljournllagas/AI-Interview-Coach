namespace InterviewCoach.Domain.DeveloperProfiles;

public sealed class DeveloperProfile
{
    public short Id { get; set; } = 1;

    public string? DisplayName { get; set; }

    public string? CurrentRole { get; set; }

    public decimal? YearsExperience { get; set; }

    public string? DefaultCareerProfileKey { get; set; }

    public string? DefaultTargetLevel { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
