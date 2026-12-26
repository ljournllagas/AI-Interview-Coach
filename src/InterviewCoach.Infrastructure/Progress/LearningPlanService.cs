using System.Text.Json;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.Progress;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Progress;

public sealed class LearningPlanService(
    AppDbContext db,
    TimeProvider clock,
    ProgressService progress)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
    };

    public async Task<DocumentOutcome<LearningPlanView>> GetAsync(
        string? careerProfileKey,
        CancellationToken cancellationToken)
    {
        var (profile, failure) = await LoadProfileAsync(careerProfileKey, cancellationToken);
        if (profile is null)
        {
            return failure!;
        }

        return Ok(await BuildViewAsync(profile, cancellationToken));
    }

    public async Task<DocumentOutcome<LearningPlanView>> SyncAsync(
        string? careerProfileKey,
        CancellationToken cancellationToken)
    {
        var (profile, failure) = await LoadProfileAsync(careerProfileKey, cancellationToken);
        if (profile is null)
        {
            return failure!;
        }

        var ranked = await LoadRankedSuggestionsAsync(profile, cancellationToken);
        var now = clock.GetUtcNow();
        foreach (var item in ranked)
        {
            var id = Guid.NewGuid();
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO learning_plan_items (
                    id, user_id, career_profile_id, competency_key, status, created_at, updated_at, completed_at)
                VALUES ({id}, {db.RequireUserId()}, {profile.ProfileId}, {item.CompetencyKey}, 'active', {now}, {now}, NULL)
                ON CONFLICT (user_id, career_profile_id, competency_key) DO NOTHING
                """,
                cancellationToken);
        }

        return Ok(await BuildViewAsync(profile, cancellationToken));
    }

    public async Task<DocumentOutcome<LearningPlanView>> AddItemAsync(
        string? careerProfileKey,
        string? competencyKey,
        CancellationToken cancellationToken)
    {
        var (profile, failure) = await LoadProfileAsync(careerProfileKey, cancellationToken);
        if (profile is null)
        {
            return failure!;
        }

        var key = competencyKey?.Trim();
        var competencies = await LoadCompetenciesAsync(profile, cancellationToken);
        if (string.IsNullOrEmpty(key)
            || !competencies.Any(row => string.Equals(row.CompetencyKey, key, StringComparison.Ordinal)))
        {
            return new DocumentOutcome<LearningPlanView>.Invalid(
                new Dictionary<string, string[]>
                {
                    ["competencyKey"] = [ProgressErrors.LearningPlanCompetencyInvalid],
                });
        }

        var now = clock.GetUtcNow();
        var id = Guid.NewGuid();
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO learning_plan_items (
                id, user_id, career_profile_id, competency_key, status, created_at, updated_at, completed_at)
            VALUES ({id}, {db.RequireUserId()}, {profile.ProfileId}, {key}, 'active', {now}, {now}, NULL)
            ON CONFLICT (user_id, career_profile_id, competency_key) DO NOTHING
            """,
            cancellationToken);

        return Ok(await BuildViewAsync(profile, cancellationToken));
    }

    public async Task<DocumentOutcome<LearningPlanView>> CompleteAsync(
        Guid id,
        string? careerProfileKey,
        CancellationToken cancellationToken)
    {
        var (profile, failure) = await LoadProfileAsync(careerProfileKey, cancellationToken);
        if (profile is null)
        {
            return failure!;
        }

        var now = clock.GetUtcNow();
        await db.LearningPlanItems
            .Where(item => item.Id == id
                && item.CareerProfileId == profile.ProfileId
                && item.Status == "active")
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(item => item.Status, "completed")
                    .SetProperty(item => item.CompletedAt, now)
                    .SetProperty(item => item.UpdatedAt, now),
                cancellationToken);

        var exists = await db.LearningPlanItems
            .AsNoTracking()
            .AnyAsync(
                item => item.Id == id && item.CareerProfileId == profile.ProfileId,
                cancellationToken);
        if (!exists)
        {
            return new DocumentOutcome<LearningPlanView>.Failed(
                ProgressErrors.LearningPlanItemNotFound.Status,
                ProgressErrors.LearningPlanItemNotFound.Code,
                ProgressErrors.LearningPlanItemNotFound.Detail);
        }

        return Ok(await BuildViewAsync(profile, cancellationToken));
    }

    private async Task<(ProgressProfileContext? Profile, DocumentOutcome<LearningPlanView>? Failure)> LoadProfileAsync(
        string? careerProfileKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(careerProfileKey))
        {
            return (
                null,
                new DocumentOutcome<LearningPlanView>.Invalid(
                    new Dictionary<string, string[]>
                    {
                        ["careerProfileKey"] = [ProgressErrors.CareerProfileRequired],
                    }));
        }

        var profile = await ProgressProfileContext.LoadAsync(
            db,
            careerProfileKey.Trim(),
            cancellationToken);
        if (profile is null)
        {
            return (
                null,
                new DocumentOutcome<LearningPlanView>.Failed(
                    ProgressErrors.CareerProfileNotFound.Status,
                    ProgressErrors.CareerProfileNotFound.Code,
                    ProgressErrors.CareerProfileNotFound.Detail));
        }

        return (profile, null);
    }

    private async Task<LearningPlanView> BuildViewAsync(
        ProgressProfileContext profile,
        CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var competencies = await LoadCompetenciesAsync(profile, cancellationToken);
        var metadata = competencies.ToDictionary(
            row => row.CompetencyKey,
            row => row,
            StringComparer.Ordinal);
        var planRows = await db.LearningPlanItems
            .AsNoTracking()
            .Where(item => item.CareerProfileId == profile.ProfileId)
            .ToListAsync(cancellationToken);
        var lastReviewed = await LoadLastReviewedAsync(profile, cancellationToken);

        var excludedCompleted = planRows
            .Where(item => item.Status == "completed")
            .Select(item => item.CompetencyKey)
            .ToHashSet(StringComparer.Ordinal);
        var skillKeysByCompetency = await LoadSkillKeysAsync(profile, cancellationToken);
        var ranked = await RankSuggestionsAsync(
            profile,
            competencies,
            skillKeysByCompetency,
            excludedCompleted,
            cancellationToken);
        var evidence = await LoadEvidenceAsync(profile, metadata, competencies, cancellationToken);

        var orderedItems = planRows
            .Where(item => item.Status == "active" && metadata.ContainsKey(item.CompetencyKey))
            .Select(item =>
            {
                var meta = metadata[item.CompetencyKey];
                DateTimeOffset? lastReviewedAt = lastReviewed.TryGetValue(item.CompetencyKey, out var completedAt)
                    ? completedAt
                    : null;
                var mastery = LearningPlanRules.ComputeMastery(
                    evidence.GetValueOrDefault(item.CompetencyKey) ?? [],
                    now,
                    lastReviewedAt);
                return new OrderedItem(
                    new LearningPlanItemView(
                        item.Id,
                        item.CompetencyKey,
                        meta.DisplayName,
                        meta.Category,
                        meta.CoverageWeight,
                        mastery.Mastery,
                        mastery.MasteryScore,
                        mastery.EvidenceCount,
                        mastery.InterviewEvidenceCount,
                        mastery.DrillEvidenceCount,
                        mastery.CodingEvidenceCount,
                        mastery.LastPracticedAt,
                        mastery.NextReviewAt,
                        mastery.ReviewDue,
                        item.CreatedAt,
                        item.UpdatedAt),
                    meta.SortOrder);
            })
            .OrderByDescending(item => item.View.ReviewDue)
            .ThenBy(item => item.View.MasteryScore.HasValue)
            .ThenBy(item => item.View.MasteryScore)
            .ThenByDescending(item => item.View.CoverageWeight)
            .ThenBy(item => item.SortOrder)
            .ThenBy(item => item.View.CompetencyKey, StringComparer.Ordinal)
            .Select(item => item.View)
            .ToList();
        var completedCount = planRows.Count(
            item => item.Status == "completed" && metadata.ContainsKey(item.CompetencyKey));
        var suggested = ranked
            .Select(item => new LearningPlanSuggestionView(
                item.CompetencyKey,
                item.DisplayName,
                item.Category,
                item.CoverageWeight,
                item.Priority,
                item.AssessedSkillCount,
                item.SkillCount))
            .ToList();
        return new LearningPlanView(
            profile.ProfileKey,
            profile.DisplayName,
            profile.VersionNumber,
            completedCount,
            orderedItems,
            suggested);
    }

    // Keyed by competency key, only for competencies of the active Learning Plan that have a review completion.
    internal async Task<IReadOnlyDictionary<string, DateTimeOffset>> LoadLastReviewedAsync(
        ProgressProfileContext profile,
        CancellationToken cancellationToken)
    {
        var items = await db.LearningPlanItems
            .AsNoTracking()
            .Where(item => item.CareerProfileId == profile.ProfileId && item.Status == "active")
            .Select(item => new { item.Id, item.CompetencyKey })
            .ToListAsync(cancellationToken);
        var keys = items.Select(item => ReviewQueueRules.LearningPlanKey(item.Id)).ToList();
        var completions = keys.Count == 0
            ? []
            : await db.ReviewCompletions
                .AsNoTracking()
                .Where(completion => completion.Source == ReviewQueueRules.SourceLearningPlan
                    && keys.Contains(completion.ItemKey))
                .Select(completion => new { completion.ItemKey, completion.CompletedAt })
                .ToListAsync(cancellationToken);
        var latest = completions
            .GroupBy(completion => completion.ItemKey, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Max(row => row.CompletedAt), StringComparer.Ordinal);
        return items
            .Where(item => latest.ContainsKey(ReviewQueueRules.LearningPlanKey(item.Id)))
            .ToDictionary(
                item => item.CompetencyKey,
                item => latest[ReviewQueueRules.LearningPlanKey(item.Id)],
                StringComparer.Ordinal);
    }

    internal async Task<List<CompetencyRow>> LoadCompetenciesAsync(
        ProgressProfileContext profile,
        CancellationToken cancellationToken)
    {
        var rows = await (
            from profileCompetency in db.ProfileCompetencies.AsNoTracking()
            join competency in db.CareerCompetencies.AsNoTracking()
                on profileCompetency.CompetencyId equals competency.Id
            where profileCompetency.CareerProfileVersionId == profile.VersionId
            orderby profileCompetency.SortOrder
            select new
            {
                competency.CompetencyKey,
                competency.DisplayName,
                competency.Category,
                competency.Description,
                profileCompetency.CoverageWeight,
                profileCompetency.SortOrder,
                profileCompetency.LevelExpectations,
            }).ToListAsync(cancellationToken);
        return rows
            .Select(row => new CompetencyRow(
                row.CompetencyKey,
                row.DisplayName,
                row.Category,
                row.Description,
                row.CoverageWeight,
                row.SortOrder,
                row.LevelExpectations))
            .ToList();
    }

    private async Task<Dictionary<string, List<string>>> LoadSkillKeysAsync(
        ProgressProfileContext profile,
        CancellationToken cancellationToken)
    {
        var rows = await (
            from profileCompetency in db.ProfileCompetencies.AsNoTracking()
            join competency in db.CareerCompetencies.AsNoTracking()
                on profileCompetency.CompetencyId equals competency.Id
            join mapping in db.ProfileCompetencySkills.AsNoTracking()
                on profileCompetency.Id equals mapping.ProfileCompetencyId
            join skill in db.SkillCatalog.AsNoTracking()
                on mapping.SkillId equals skill.Id
            where profileCompetency.CareerProfileVersionId == profile.VersionId
                && skill.Status == "active"
            select new { competency.CompetencyKey, skill.SkillKey }).ToListAsync(cancellationToken);
        return rows
            .GroupBy(row => row.CompetencyKey, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.Select(row => row.SkillKey).ToList(),
                StringComparer.Ordinal);
    }

    private async Task<IReadOnlyList<LearningPlanRankedCompetency>> LoadRankedSuggestionsAsync(
        ProgressProfileContext profile,
        CancellationToken cancellationToken)
    {
        var competencies = await LoadCompetenciesAsync(profile, cancellationToken);
        var skillKeys = await LoadSkillKeysAsync(profile, cancellationToken);
        var planRows = await db.LearningPlanItems
            .AsNoTracking()
            .Where(item => item.CareerProfileId == profile.ProfileId && item.Status == "completed")
            .Select(item => item.CompetencyKey)
            .ToListAsync(cancellationToken);
        return await RankSuggestionsAsync(
            profile,
            competencies,
            skillKeys,
            planRows.ToHashSet(StringComparer.Ordinal),
            cancellationToken);
    }

    private async Task<IReadOnlyList<LearningPlanRankedCompetency>> RankSuggestionsAsync(
        ProgressProfileContext profile,
        IReadOnlyList<CompetencyRow> competencies,
        IReadOnlyDictionary<string, List<string>> skillKeysByCompetency,
        IReadOnlySet<string> excludedCompleted,
        CancellationToken cancellationToken)
    {
        var ranks = new Dictionary<string, int>(StringComparer.Ordinal);
        var progressOutcome = await progress.GetSkillsAsync(profile.ProfileKey, cancellationToken);
        if (progressOutcome is DocumentOutcome<SkillsProgressView>.Ok ok)
        {
            foreach (var skill in ok.Value.Skills)
            {
                var rank = ProficiencyRank(skill.Proficiency);
                if (rank > 0)
                {
                    ranks[skill.SkillKey] = rank;
                }
            }
        }

        var sources = competencies
            .Select(row => new LearningPlanCompetencySource(
                row.CompetencyKey,
                row.DisplayName,
                row.Category,
                row.CoverageWeight,
                row.SortOrder,
                skillKeysByCompetency.GetValueOrDefault(row.CompetencyKey) ?? []))
            .ToList();
        return LearningPlanRules.RankSuggestions(sources, ranks, excludedCompleted, 3);
    }

    internal async Task<Dictionary<string, List<LearningEvidence>>> LoadEvidenceAsync(
        ProgressProfileContext profile,
        IReadOnlyDictionary<string, CompetencyRow> metadata,
        IReadOnlyList<CompetencyRow> competencies,
        CancellationToken cancellationToken)
    {
        var evidence = new Dictionary<string, List<LearningEvidence>>(StringComparer.Ordinal);
        void Add(string competencyKey, LearningEvidence item)
        {
            if (!metadata.ContainsKey(competencyKey))
            {
                return;
            }

            if (!evidence.TryGetValue(competencyKey, out var list))
            {
                list = [];
                evidence[competencyKey] = list;
            }

            list.Add(item);
        }

        var interviewRows = await (
            from evaluation in db.AnswerEvaluations.AsNoTracking()
            join turn in db.InterviewTurns.AsNoTracking() on evaluation.TurnId equals turn.Id
            join interview in db.Interviews.AsNoTracking() on turn.InterviewId equals interview.Id
            where interview.CareerProfileId == profile.ProfileId
                && interview.Status == InterviewStatuses.Ended
                && turn.CompetencyKey != string.Empty
            select new { turn.CompetencyKey, evaluation.Scores, evaluation.CreatedAt })
            .ToListAsync(cancellationToken);
        foreach (var row in interviewRows)
        {
            Add(
                row.CompetencyKey,
                new LearningEvidence(
                    LearningPlanRules.SourceInterview,
                    ScoreFromJson(row.Scores),
                    row.CreatedAt));
        }

        var options = competencies
            .Select(row => new PrepBriefCompetencyOption(
                row.CompetencyKey,
                row.DisplayName,
                row.Description,
                row.LevelExpectations,
                row.SortOrder))
            .ToList();
        var drills = await db.PracticeDrills
            .AsNoTracking()
            .Where(drill => drill.CareerProfileId == profile.ProfileId
                && drill.Status == PracticeDrillStatuses.Evaluated)
            .Select(drill => new
            {
                drill.Question,
                drill.CompetencyKey,
                drill.Evaluation,
                drill.EvaluatedAt,
                drill.UpdatedAt,
            })
            .ToListAsync(cancellationToken);
        foreach (var drill in drills)
        {
            var competencyKey = drill.CompetencyKey;
            if (string.IsNullOrWhiteSpace(competencyKey) || competencyKey == "prep-brief")
            {
                competencyKey = PrepBriefCompetencyMatcher.Match(drill.Question, options)?.Key;
            }

            if (competencyKey is null || !metadata.ContainsKey(competencyKey))
            {
                continue;
            }

            var score = ScoreFromJson(drill.Evaluation);
            if (score is null)
            {
                continue;
            }

            Add(
                competencyKey,
                new LearningEvidence(
                    LearningPlanRules.SourcePracticeDrill,
                    score,
                    drill.EvaluatedAt ?? drill.UpdatedAt));
        }

        var attempts = await db.CodingAttempts
            .AsNoTracking()
            .Where(attempt => attempt.CareerProfileKey == profile.ProfileKey)
            .Select(attempt => new
            {
                attempt.ChallengeKey,
                attempt.Status,
                attempt.PassedTests,
                attempt.TotalTests,
                attempt.CreatedAt,
            })
            .ToListAsync(cancellationToken);
        foreach (var attempt in attempts)
        {
            var competencyKey = LearningPlanRules.CompetencyForChallenge(
                profile.ProfileKey,
                attempt.ChallengeKey);
            if (competencyKey is null || !metadata.ContainsKey(competencyKey))
            {
                continue;
            }

            Add(
                competencyKey,
                new LearningEvidence(
                    LearningPlanRules.SourceCodingLab,
                    LearningPlanRules.CodingScore(
                        attempt.PassedTests,
                        attempt.TotalTests,
                        attempt.Status),
                    attempt.CreatedAt));
        }

        return evidence;
    }

    private static int? ScoreFromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<EvaluationJson>(json, JsonOptions);
            if (parsed?.Dimensions is null)
            {
                return null;
            }

            var scores = parsed.Dimensions
                .Where(dimension => dimension?.Score is not null)
                .Select(dimension => (decimal)dimension!.Score!.Value)
                .ToList();
            return scores.Count == 0
                ? null
                : LearningPlanRules.RoundScore(scores.Average() * 10m);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static int ProficiencyRank(string? proficiency) => proficiency switch
    {
        "beginner" => 1,
        "basic" => 2,
        "intermediate" => 3,
        "advanced" => 4,
        "expert" => 5,
        _ => 0,
    };

    private static DocumentOutcome<LearningPlanView> Ok(LearningPlanView view) =>
        new DocumentOutcome<LearningPlanView>.Ok(view);

    internal sealed record CompetencyRow(
        string CompetencyKey,
        string DisplayName,
        string Category,
        string Description,
        decimal CoverageWeight,
        int SortOrder,
        string LevelExpectations);

    private sealed record OrderedItem(LearningPlanItemView View, int SortOrder);

    private sealed record EvaluationDimensionJson(int? Score);

    private sealed record EvaluationJson(IReadOnlyList<EvaluationDimensionJson?>? Dimensions);
}
