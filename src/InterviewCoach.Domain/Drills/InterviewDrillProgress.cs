using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Drills;

public sealed class InterviewDrillProgress : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public string ProfileKey { get; set; } = string.Empty;

    public string DrillId { get; set; } = string.Empty;

    public string CompetencyKey { get; set; } = string.Empty;

    public string Rating { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
