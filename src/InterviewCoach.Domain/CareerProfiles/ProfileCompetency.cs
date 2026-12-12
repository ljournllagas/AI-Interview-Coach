namespace InterviewCoach.Domain.CareerProfiles;

public sealed class ProfileCompetency
{
    public Guid Id { get; set; }

    public Guid CareerProfileVersionId { get; set; }

    public Guid CompetencyId { get; set; }

    public CareerCompetency Competency { get; set; } = null!;

    public int SortOrder { get; set; }

    public decimal CoverageWeight { get; set; }

    public string LevelExpectations { get; set; } = "{}";

    public string ScenarioSeeds { get; set; } = "[]";

    public List<ProfileCompetencySkill> Skills { get; set; } = [];
}
