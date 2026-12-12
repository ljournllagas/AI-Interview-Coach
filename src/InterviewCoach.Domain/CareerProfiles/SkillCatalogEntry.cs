namespace InterviewCoach.Domain.CareerProfiles;

public sealed class SkillCatalogEntry
{
    public Guid Id { get; set; }

    public string SkillKey { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string Category { get; set; } = string.Empty;

    public string Origin { get; set; } = string.Empty;

    public string Status { get; set; } = "active";

    public DateTimeOffset CreatedAt { get; set; }
}
