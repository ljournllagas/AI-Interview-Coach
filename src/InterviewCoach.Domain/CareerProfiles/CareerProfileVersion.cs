namespace InterviewCoach.Domain.CareerProfiles;

public sealed class CareerProfileVersion
{
    public Guid Id { get; set; }

    public Guid CareerProfileId { get; set; }

    public CareerProfile CareerProfile { get; set; } = null!;

    public int VersionNumber { get; set; }

    public string Status { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string QuestionBlueprint { get; set; } = "{}";

    public string RubricDefinition { get; set; } = "{}";

    public string RubricVersion { get; set; } = string.Empty;

    public string CodingCapabilities { get; set; } = "[]";

    public string? ChangeNotes { get; set; }

    public string ContentHash { get; set; } = string.Empty;

    public DateTimeOffset PublishedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public List<ProfileCompetency> Competencies { get; set; } = [];
}
