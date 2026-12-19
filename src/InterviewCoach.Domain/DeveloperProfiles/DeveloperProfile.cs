using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.DeveloperProfiles;

public sealed class DeveloperProfile : IUserOwned
{
    public Guid UserId { get; set; }

    public string? DisplayName { get; set; }

    public string? CurrentRole { get; set; }

    public decimal? YearsExperience { get; set; }

    public string? DefaultTargetLevel { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
