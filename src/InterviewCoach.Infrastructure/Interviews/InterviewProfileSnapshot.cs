using System.Text.Json;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Interviews;

public sealed record ProfileSnapshot(
    CareerProfile Profile,
    CareerProfileVersion Version,
    IReadOnlyList<PlanCompetencySource> Competencies,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, decimal>> QuestionBlueprint);

// Loads the published, current profile version the read views do not expose (R2/R3).
public sealed class InterviewProfileSnapshot(AppDbContext db)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly InterviewPlanner planner = new();

    public async Task<ProfileSnapshot?> LoadAsync(string profileKey, CancellationToken ct)
    {
        var version = await db.CareerProfileVersions
            .AsNoTracking()
            .Include(version => version.CareerProfile)
            .Include(version => version.Competencies).ThenInclude(competency => competency.Competency)
            .Include(version => version.Competencies).ThenInclude(competency => competency.Skills)
                .ThenInclude(skill => skill.Skill)
            .SingleOrDefaultAsync(
                version => version.CareerProfile.ProfileKey == profileKey
                    && version.CareerProfile.LifecycleStatus == "active"
                    && version.CareerProfile.CurrentVersionNumber == version.VersionNumber
                    && version.Status == "published",
                ct);

        if (version is null)
        {
            return null;
        }

        var competencies = version.Competencies
            .OrderBy(competency => competency.SortOrder)
            .Select(competency => new PlanCompetencySource(
                competency.Competency.CompetencyKey,
                competency.Competency.DisplayName,
                competency.CoverageWeight,
                Deserialize<Dictionary<string, string>>(competency.LevelExpectations) ?? [],
                Deserialize<List<string>>(competency.ScenarioSeeds) ?? [],
                competency.Skills
                    .OrderByDescending(skill => skill.RelevanceWeight)
                    .ThenBy(skill => skill.Skill.SkillKey, StringComparer.Ordinal)
                    .Select(skill => skill.Skill.SkillKey)
                    .ToList(),
                competency.SortOrder))
            .ToList();

        var blueprint = Deserialize<Dictionary<string, Dictionary<string, decimal>>>(version.QuestionBlueprint) ?? [];
        var questionBlueprint = blueprint.ToDictionary(
            entry => entry.Key,
            entry => (IReadOnlyDictionary<string, decimal>)entry.Value,
            StringComparer.Ordinal);

        return new ProfileSnapshot(version.CareerProfile, version, competencies, questionBlueprint);
    }

    public async Task<IReadOnlyList<PriorTurnEvidence>> PriorTurnsAsync(
        string profileKey,
        CancellationToken ct) =>
        await (
            from turn in db.InterviewTurns
            join interview in db.Interviews on turn.InterviewId equals interview.Id
            // Theme history spans every profile; behavioral keys match no competency of another profile.
            where (interview.CareerProfileKey == profileKey
                    || turn.CompetencyKey.StartsWith(BehavioralThemes.Prefix))
                && (interview.Status == InterviewStatuses.Ended
                    || interview.Status == InterviewStatuses.Abandoned
                    || interview.Status == InterviewStatuses.Expired)
                && turn.AnsweredAt != null
            select new PriorTurnEvidence(turn.CompetencyKey, turn.AnsweredAt!.Value))
        .ToListAsync(ct);

    public InterviewPlan BuildPlan(
        ProfileSnapshot snapshot,
        string targetLevel,
        JobDescriptionSignals? signals,
        IReadOnlyList<PriorTurnEvidence> priorTurns,
        int durationLimitMinutes,
        string reasoningModelId,
        string channel,
        string? targetCompetencyKey = null,
        DesignProblem? problem = null)
    {
        var input = new PlanInput(
            snapshot.Profile.ProfileKey,
            snapshot.Version.VersionNumber,
            snapshot.Version.RubricVersion,
            targetLevel,
            snapshot.Competencies,
            signals,
            priorTurns,
            durationLimitMinutes,
            reasoningModelId,
            snapshot.QuestionBlueprint,
            channel,
            targetCompetencyKey);
        return problem is null ? planner.Build(input) : planner.BuildDesignRound(input, problem);
    }

    public string Serialize(InterviewPlan plan) => planner.Serialize(plan);

    private static T? Deserialize<T>(string json)
        where T : class =>
        JsonSerializer.Deserialize<T>(json, JsonOptions);
}
