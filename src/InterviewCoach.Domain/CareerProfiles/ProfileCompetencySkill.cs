namespace InterviewCoach.Domain.CareerProfiles;

public sealed class ProfileCompetencySkill
{
    public Guid ProfileCompetencyId { get; set; }

    public Guid SkillId { get; set; }

    public SkillCatalogEntry Skill { get; set; } = null!;

    public decimal RelevanceWeight { get; set; }
}
