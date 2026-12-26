using System.Text.Json;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Progress;

// Computed on each read. It writes nothing and calls no provider.
public sealed class ReadinessService(AppDbContext db, InterviewProfileSnapshot profiles, TimeProvider clock)
{
    private static readonly string[] Levels =
    [
        InterviewTargetLevels.Junior,
        InterviewTargetLevels.Mid,
        InterviewTargetLevels.Senior,
        InterviewTargetLevels.Architect,
    ];

    public async Task<DocumentOutcome<ReadinessView>> GetAsync(
        string? careerProfileKey,
        string? targetLevel,
        CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(careerProfileKey))
        {
            errors["careerProfileKey"] = [ProgressErrors.CareerProfileRequired];
        }

        if (!Levels.Contains(targetLevel))
        {
            errors["targetLevel"] = ["Choose a target level."];
        }

        if (errors.Count > 0)
        {
            return new DocumentOutcome<ReadinessView>.Invalid(errors);
        }

        var profile = await profiles.LoadAsync(careerProfileKey!.Trim(), ct);
        if (profile is null)
        {
            var error = ProgressErrors.CareerProfileNotFound;
            return new DocumentOutcome<ReadinessView>.Failed(error.Status, error.Code, error.Detail);
        }

        var level = targetLevel!;
        var rubricVersion = profile.Version.RubricVersion;
        var now = clock.GetUtcNow();
        var cutoff = now.AddDays(-ReadinessRules.WindowDays);

        var interviews = await db.Interviews
            .AsNoTracking()
            .Where(interview => interview.CareerProfileId == profile.Profile.Id
                && interview.Mode == InterviewModes.Interview
                && interview.Status == InterviewStatuses.Ended
                && interview.TargetLevel == level
                && interview.EndedAt >= cutoff)
            .Select(interview => new { interview.Id, interview.EndedAt, interview.RubricVersion, interview.Format })
            .ToListAsync(ct);
        var reports = await ReportsAsync(interviews.Select(interview => interview.Id).ToList(), ct);
        var counted = interviews
            .Where(interview => interview.RubricVersion == rubricVersion)
            .ToDictionary(interview => interview.Id, interview => interview.EndedAt!.Value);

        // A design round is no counted report; its Turns and drills below are still competency evidence.
        var standard = interviews
            .Where(interview => interview.Format == InterviewFormats.Standard)
            .Select(interview => interview.Id)
            .ToHashSet();
        var countedReports = counted
            .Where(interview => standard.Contains(interview.Key) && reports.ContainsKey(interview.Key))
            .Select(interview => new ReadinessReport(
                interview.Key,
                interview.Value,
                reports[interview.Key].Overall,
                reports[interview.Key].Dimensions
                    .Select(dimension => new ReadinessDimension(
                        dimension.Key,
                        dimension.DisplayName,
                        dimension.Assessed ? dimension.Score : null))
                    .ToList()))
            .ToList();
        var evaluations = await TurnEvaluationsAsync(counted, ct);
        evaluations.AddRange(await DrillEvaluationsAsync(profile.Profile.Id, level, rubricVersion, cutoff, ct));

        var rubric = await RubricSnapshot.LoadAsync(db, profile.Version.Id, ct);
        var result = ReadinessRules.Evaluate(new ReadinessEvidence(
            level,
            !(profile.QuestionBlueprint.TryGetValue(level, out var mix)
                && mix.ContainsKey(BehavioralThemes.QuestionType)),
            profile.Competencies
                .Select(competency => new ReadinessCompetency(
                    competency.Key, competency.DisplayName, competency.CoverageWeight))
                .ToList(),
            rubric?.Dimensions.Select(dimension => dimension.Key).ToList() ?? [],
            countedReports,
            evaluations));

        var rubricChanged = result.State == ReadinessRules.NotEnoughEvidence
            && interviews.Any(interview => interview.RubricVersion != rubricVersion
                && standard.Contains(interview.Id)
                && reports.ContainsKey(interview.Id));
        return new DocumentOutcome<ReadinessView>.Ok(new ReadinessView(
            profile.Profile.ProfileKey,
            level,
            rubricVersion,
            result.State,
            result.Met,
            result.Total,
            result.Requirements,
            ReadinessRules.WindowDays,
            now,
            rubricChanged));
    }

    // The newest version of each Interview, when it is completed and has an overall score.
    private async Task<Dictionary<Guid, ProgressService.ParsedReport>> ReportsAsync(
        List<Guid> interviewIds,
        CancellationToken ct)
    {
        var rows = await db.InterviewReports
            .AsNoTracking()
            .Where(report => interviewIds.Contains(report.InterviewId))
            .Select(report => new { report.InterviewId, report.Version, report.Status, report.Report })
            .ToListAsync(ct);
        var parsed = new Dictionary<Guid, ProgressService.ParsedReport>();
        foreach (var group in rows.GroupBy(row => row.InterviewId))
        {
            var latest = group.MaxBy(row => row.Version)!;
            if (latest.Status == ReportStatuses.Completed
                && ProgressService.ParseReport(latest.Report) is { } report)
            {
                parsed[group.Key] = report;
            }
        }

        return parsed;
    }

    private async Task<List<ReadinessEvaluation>> TurnEvaluationsAsync(
        Dictionary<Guid, DateTimeOffset> endedAtByInterview,
        CancellationToken ct)
    {
        var interviewIds = endedAtByInterview.Keys.ToList();
        var rows = await (
            from evaluation in db.AnswerEvaluations.AsNoTracking()
            join turn in db.InterviewTurns.AsNoTracking() on evaluation.TurnId equals turn.Id
            where interviewIds.Contains(evaluation.InterviewId)
            select new
            {
                evaluation.InterviewId,
                evaluation.Scores,
                turn.CompetencyKey,
                turn.Sequence,
            }).ToListAsync(ct);

        return rows
            .Select(row => Parse(
                row.Scores, row.CompetencyKey, endedAtByInterview[row.InterviewId], row.Sequence))
            .OfType<ReadinessEvaluation>()
            .ToList();
    }

    private async Task<IEnumerable<ReadinessEvaluation>> DrillEvaluationsAsync(
        Guid profileId,
        string level,
        string rubricVersion,
        DateTimeOffset cutoff,
        CancellationToken ct)
    {
        // The join on Interviews also drops a drill that came from a Prep Brief.
        var rows = await (
            from drill in db.PracticeDrills.AsNoTracking()
            join interview in db.Interviews.AsNoTracking() on drill.SourceInterviewId equals (Guid?)interview.Id
            join version in db.CareerProfileVersions.AsNoTracking() on drill.CareerProfileVersionId equals version.Id
            where drill.CareerProfileId == profileId
                && drill.TargetLevel == level
                && drill.Status == PracticeDrillStatuses.Evaluated
                && drill.EvaluatedAt >= cutoff
                && interview.Mode == InterviewModes.Interview
                && version.RubricVersion == rubricVersion
            select new
            {
                drill.Evaluation,
                drill.CompetencyKey,
                drill.EvaluatedAt,
                Sequence = db.InterviewTurns
                    .Where(turn => turn.Id == drill.SourceTurnId)
                    .Select(turn => (int?)turn.Sequence)
                    .FirstOrDefault(),
            }).ToListAsync(ct);

        return rows
            .Select(row => Parse(row.Evaluation, row.CompetencyKey, row.EvaluatedAt!.Value, row.Sequence ?? 0))
            .OfType<ReadinessEvaluation>();
    }

    // Turn and drill evaluations share this stored shape. Any other shape is skipped.
    private static ReadinessEvaluation? Parse(string? json, string competencyKey, DateTimeOffset time, int sequence)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("dimensions", out var dimensions)
                || dimensions.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var scores = new List<int>();
            foreach (var item in dimensions.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.Object
                    && item.TryGetProperty("assessed", out var assessed)
                    && assessed.ValueKind == JsonValueKind.True
                    && item.TryGetProperty("score", out var score)
                    && score.ValueKind == JsonValueKind.Number
                    && score.TryGetInt32(out var value))
                {
                    scores.Add(value);
                }
            }

            int? clearParts = null;
            if (BehavioralThemes.Find(competencyKey) is not null
                && root.TryGetProperty("star", out var star)
                && star.ValueKind == JsonValueKind.Object)
            {
                clearParts = new[] { "situation", "task", "action", "result" }.Count(name =>
                    star.TryGetProperty(name, out var part)
                    && part.ValueKind == JsonValueKind.Object
                    && part.TryGetProperty("rating", out var rating)
                    && rating.ValueKind == JsonValueKind.String
                    && rating.GetString() == "clear");
            }

            return new ReadinessEvaluation(competencyKey, scores, clearParts, time, sequence);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
