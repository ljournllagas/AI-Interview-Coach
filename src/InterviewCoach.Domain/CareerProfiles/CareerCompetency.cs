namespace InterviewCoach.Domain.CareerProfiles;

public sealed class CareerCompetency
{
    public Guid Id { get; set; }

    public string CompetencyKey { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string Category { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
}
