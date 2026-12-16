using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.Progress;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Progress;

public sealed class LearningRecommendationService(AppDbContext db, TimeProvider clock)
{
    public async Task<DocumentOutcome<IReadOnlyList<LearningRecommendationView>>> ListAsync(
        string? careerProfileKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(careerProfileKey))
        {
            return InvalidList();
        }

        var profile = await ProgressProfileContext.LoadAsync(
            db,
            careerProfileKey.Trim(),
            cancellationToken);
        if (profile is null)
        {
            return FailedList(ProgressErrors.CareerProfileNotFound);
        }

        var rows = await db.LearningRecommendations
            .AsNoTracking()
            .Where(row => row.CareerProfileId == profile.ProfileId && row.Status == "active")
            .ToListAsync(cancellationToken);
        var ordered = rows
            .OrderByDescending(row => row.RecurrenceCount)
            .ThenByDescending(row => row.UpdatedAt)
            .ThenBy(row => row.Id)
            .ToList();
        return new DocumentOutcome<IReadOnlyList<LearningRecommendationView>>.Ok(
            await ToViewsAsync(profile, ordered, cancellationToken));
    }

    public async Task<DocumentOutcome<LearningRecommendationView>> CompleteAsync(
        Guid id,
        string? careerProfileKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(careerProfileKey))
        {
            return Invalid<LearningRecommendationView>(
                "careerProfileKey",
                ProgressErrors.CareerProfileRequired);
        }

        var profile = await ProgressProfileContext.LoadAsync(
            db,
            careerProfileKey.Trim(),
            cancellationToken);
        if (profile is null)
        {
            return Failed<LearningRecommendationView>(ProgressErrors.CareerProfileNotFound);
        }

        var now = clock.GetUtcNow();
        await db.LearningRecommendations
            .Where(recommendation => recommendation.Id == id
                && recommendation.CareerProfileId == profile.ProfileId
                && recommendation.Status == "active")
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(recommendation => recommendation.Status, "completed")
                    .SetProperty(recommendation => recommendation.CompletedAt, now)
                    .SetProperty(recommendation => recommendation.UpdatedAt, now),
                cancellationToken);

        // A concurrent complete may have won the active-row update; reload the stored completion.
        var row = await db.LearningRecommendations
            .AsNoTracking()
            .FirstOrDefaultAsync(
                recommendation => recommendation.Id == id
                    && recommendation.CareerProfileId == profile.ProfileId,
                cancellationToken);
        if (row is null)
        {
            return Failed<LearningRecommendationView>(ProgressErrors.LearningRecommendationNotFound);
        }

        var views = await ToViewsAsync(profile, [row], cancellationToken);
        return Ok(views[0]);
    }

    private async Task<IReadOnlyList<LearningRecommendationView>> ToViewsAsync(
        ProgressProfileContext profile,
        IReadOnlyList<LearningRecommendation> rows,
        CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var competencyKeys = rows
            .Select(row => row.CompetencyKey)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var competencyRows = await db.CareerCompetencies
            .AsNoTracking()
            .Where(competency => competencyKeys.Contains(competency.CompetencyKey))
            .Select(competency => new { competency.CompetencyKey, competency.DisplayName })
            .ToListAsync(cancellationToken);
        var competencyNames = competencyRows.ToDictionary(
            competency => competency.CompetencyKey,
            competency => competency.DisplayName,
            StringComparer.Ordinal);

        var skillIds = rows
            .Where(row => row.SkillId is not null)
            .Select(row => row.SkillId!.Value)
            .Distinct()
            .ToList();
        var skills = skillIds.Count == 0
            ? []
            : await db.SkillCatalog
                .AsNoTracking()
                .Where(skill => skillIds.Contains(skill.Id))
                .Select(skill => new { skill.Id, skill.SkillKey, skill.DisplayName })
                .ToListAsync(cancellationToken);
        var skillById = skills.ToDictionary(skill => skill.Id);

        return rows
            .Select(row =>
            {
                string? skillKey = null;
                string? skillDisplayName = null;
                if (row.SkillId is { } skillId && skillById.TryGetValue(skillId, out var skill))
                {
                    skillKey = skill.SkillKey;
                    skillDisplayName = skill.DisplayName;
                }

                return new LearningRecommendationView(
                    row.Id,
                    profile.ProfileKey,
                    row.CompetencyKey,
                    competencyNames.GetValueOrDefault(row.CompetencyKey) ?? row.CompetencyKey,
                    row.SkillId,
                    skillKey,
                    skillDisplayName,
                    row.Title,
                    row.Activity,
                    row.Rationale,
                    row.RecurrenceCount,
                    row.Status,
                    row.SourceInterviewId,
                    row.CreatedAt,
                    row.UpdatedAt,
                    row.CompletedAt);
            })
            .ToList();
    }

    private static DocumentOutcome<IReadOnlyList<LearningRecommendationView>> InvalidList() =>
        new DocumentOutcome<IReadOnlyList<LearningRecommendationView>>.Invalid(
            new Dictionary<string, string[]>
            {
                ["careerProfileKey"] = [ProgressErrors.CareerProfileRequired],
            });

    private static DocumentOutcome<IReadOnlyList<LearningRecommendationView>> FailedList(
        (int Status, string Code, string Detail) error) =>
        new DocumentOutcome<IReadOnlyList<LearningRecommendationView>>.Failed(
            error.Status,
            error.Code,
            error.Detail);

    private static DocumentOutcome<T> Ok<T>(T value) => new DocumentOutcome<T>.Ok(value);

    private static DocumentOutcome<T> Invalid<T>(string field, string message) =>
        new DocumentOutcome<T>.Invalid(new Dictionary<string, string[]> { [field] = [message] });

    private static DocumentOutcome<T> Failed<T>((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(error.Status, error.Code, error.Detail);
}
