namespace InterviewCoach.Domain.CareerProfiles;

public sealed class CareerProfile
{
    public Guid Id { get; set; }

    public string ProfileKey { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string LifecycleStatus { get; set; } = string.Empty;

    public int? CurrentVersionNumber { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public List<CareerProfileVersion> Versions { get; set; } = [];
}
