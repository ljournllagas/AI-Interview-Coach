using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Application.Leaderboards;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.Leaderboards;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Leaderboards;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.Progress;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace InterviewCoach.Infrastructure.Interviews;

// One versioned report per Interview; the pending insert is the single-winner claim (R5/R6).
public sealed class ReportService(
    AppDbContext db,
    IGenerativeAIProvider ai,
    InterviewBudget budget,
    InterviewSweep sweep,
    GeminiOptions gemini,
    LearningRecommendationWriter recommendationWriter,
    ScoreEventWriter scoreEvents,
    DesignCheckService designChecks,
    TimeProvider clock)
{
    private static readonly TimeSpan PendingRetryAfter = TimeSpan.FromMinutes(2);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly InterviewPlanner Planner = new();

    public async Task<InterviewReport> GenerateAsync(Interview interview, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var (row, claimed) = await ClaimAsync(interview.Id, now, ct);
        if (!claimed)
        {
            // Another request owns this version; return the winner without calling the model.
            await budget.ReconcileAsync(interview, ct);
            return row;
        }

        try
        {
            return await GenerateClaimedAsync(interview, row, now, ct);
        }
        catch (Exception)
        {
            // A version must never stay pending with a held reservation, whatever ended generation (R5/R9).
            return await FinishAsync(
                interview, row, ReportStatuses.Failed, null, null, false, now, CancellationToken.None);
        }
    }

    private async Task<InterviewReport> GenerateClaimedAsync(
        Interview interview,
        InterviewReport row,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var turns = await db.InterviewTurns
            .AsNoTracking()
            .Where(turn => turn.InterviewId == interview.Id)
            .OrderBy(turn => turn.Sequence)
            .ToListAsync(ct);
        if (!turns.Any(turn => !string.IsNullOrWhiteSpace(turn.Answer)))
        {
            // A no-answered-Turn report is failed without a model call (R5).
            return await FinishAsync(interview, row, ReportStatuses.Failed, null, null, false, now, ct);
        }

        var rubric = await RubricSnapshot.LoadAsync(db, interview.CareerProfileVersionId, ct);
        if (rubric is null)
        {
            return await FinishAsync(interview, row, ReportStatuses.Failed, null, null, false, now, ct);
        }

        var competencySkillKeys = await CompetencySkillKeysAsync(interview.CareerProfileVersionId, ct);
        var competencyDescriptions = await CompetencyDescriptionsAsync(interview.CareerProfileVersionId, ct);
        var evaluations = await LoadEvaluationsAsync(interview.Id, ct);
        var plan = ParsePlan(interview.Plan);
        var evidence = turns
            .Select(turn => new ReportTurnEvidence(
                turn.Sequence,
                turn.CompetencyKey,
                !string.IsNullOrWhiteSpace(turn.Answer)))
            .ToList();

        // The checklist call runs beside the report call. It is awaited on every path, because it has its own scope.
        var designCheck = interview.Format == InterviewFormats.DesignRound
            ? designChecks.RunAsync(interview.Id, row.Version, ct)
            : null;
        ReportModel model;
        string modelId;
        try
        {
            var result = await ai.GenerateStructuredAsync<ReportModel>(
                new StructuredRequest(
                    ReportPrompts.OperationId(interview.Id, row.Version),
                    TaskAliases.TextReasoning,
                    ReportPrompts.SystemInstruction,
                    ReportPrompts.UserContent(new ReportPromptInput(
                        plan,
                        interview.TargetLevel,
                        interview.StartingLevel,
                        interview.Mode,
                        rubric,
                        turns
                            .Select(turn => new ReportPromptTurn(
                                turn.Sequence,
                                turn.Question,
                                turn.Answer,
                                turn.CompetencyKey,
                                turn.QuestionType))
                            .ToList(),
                        evaluations,
                        competencySkillKeys,
                        competencyDescriptions,
                        DesignBoardText.Of(turns.LastOrDefault(turn => turn.Answer is not null)?.AnswerBoard))),
                    ReportPrompts.SchemaJson,
                    interview.Id),
                ct);
            model = result.Value;
            modelId = result.ModelId;
        }
        catch (AiException)
        {
            // Every AI error becomes a failed row; the ended request still returns 200 (R5).
            return await FinishAsync(interview, row, ReportStatuses.Failed, null, null, false, now, ct);
        }
        finally
        {
            if (designCheck is not null)
            {
                await designCheck;
            }
        }

        var document = ReportValidation.Normalize(
            model,
            rubric,
            plan,
            evidence,
            evaluations,
            interview.TargetLevel,
            interview.StartingLevel,
            competencySkillKeys);
        if (document is null)
        {
            return await FinishAsync(interview, row, ReportStatuses.Failed, null, null, false, now, ct);
        }

        return await FinishAsync(
            interview,
            row,
            ReportStatuses.Completed,
            JsonSerializer.Serialize(
                designCheck is null ? document : document with { DesignCheck = await designCheck }, JsonOptions),
            document.AssessedLevel,
            ReportValidation.IsPartial(document),
            now,
            ct,
            modelId,
            document.Recommendations);
    }

    private async Task<IReadOnlyDictionary<string, string>> CompetencyDescriptionsAsync(
        Guid careerProfileVersionId,
        CancellationToken ct)
    {
        var rows = await db.ProfileCompetencies
            .AsNoTracking()
            .Where(profileCompetency => profileCompetency.CareerProfileVersionId == careerProfileVersionId)
            .Select(profileCompetency => new
            {
                profileCompetency.Competency.CompetencyKey,
                profileCompetency.Competency.Description,
            })
            .ToListAsync(ct);

        return rows.ToDictionary(
            row => row.CompetencyKey,
            row => row.Description,
            StringComparer.Ordinal);
    }

    private async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> CompetencySkillKeysAsync(
        Guid careerProfileVersionId,
        CancellationToken ct)
    {
        var rows = await (
            from profileCompetency in db.ProfileCompetencies.AsNoTracking()
            join mapping in db.ProfileCompetencySkills.AsNoTracking()
                on profileCompetency.Id equals mapping.ProfileCompetencyId
            join skill in db.SkillCatalog.AsNoTracking()
                on mapping.SkillId equals skill.Id
            where profileCompetency.CareerProfileVersionId == careerProfileVersionId
                && skill.Status == "active"
            select new
            {
                profileCompetency.Competency.CompetencyKey,
                SkillKey = skill.SkillKey,
                mapping.RelevanceWeight,
            }).ToListAsync(ct);

        return rows
            .GroupBy(row => row.CompetencyKey, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<string>)group
                    .OrderByDescending(row => row.RelevanceWeight)
                    .ThenBy(row => row.SkillKey, StringComparer.Ordinal)
                    .Select(row => row.SkillKey)
                    .ToList(),
                StringComparer.Ordinal);
    }

    public async Task<DocumentOutcome<ReportView>> ReadAsync(Guid interviewId, CancellationToken ct)
    {
        await sweep.RunAsync(ct);
        var interview = await db.Interviews
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == interviewId, ct);
        if (interview is null)
        {
            return Failed<ReportView>(InterviewErrors.NotFound);
        }

        var report = await LatestAsync(interviewId, ct);
        if (interview.Status != InterviewStatuses.Ended || report is null)
        {
            return Failed<ReportView>(InterviewErrors.ReportNotFound);
        }

        return Ok(await ViewAsync(report, interview, ct));
    }

    public async Task<DocumentOutcome<ReportSnapshot>> ReadSnapshotAsync(Guid interviewId, CancellationToken ct)
    {
        var interview = await db.Interviews
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == interviewId, ct);
        if (interview is null)
        {
            return Failed<ReportSnapshot>(InterviewErrors.NotFound);
        }

        var report = await LatestAsync(interviewId, ct);
        if (interview.Status != InterviewStatuses.Ended || report is null)
        {
            return Failed<ReportSnapshot>(InterviewErrors.ReportNotFound);
        }

        if (report.Status != ReportStatuses.Completed || report.Report is null)
        {
            return Failed<ReportSnapshot>(InterviewErrors.ReportNotFound);
        }

        ReportDocument? document;
        try
        {
            document = JsonSerializer.Deserialize<ReportDocument>(report.Report, JsonOptions);
        }
        catch (JsonException)
        {
            return Failed<ReportSnapshot>(InterviewErrors.ReportNotFound);
        }

        if (document is null)
        {
            return Failed<ReportSnapshot>(InterviewErrors.ReportNotFound);
        }

        document = document with
        {
            Dimensions = document.Dimensions ?? [],
            Weaknesses = document.Weaknesses ?? [],
        };

        return Ok(new ReportSnapshot(document, await LoadEvaluationViewsAsync(interviewId, ct)));
    }

    public async Task<DocumentOutcome<ReportView>> RetryAsync(Guid interviewId, CancellationToken ct)
    {
        await sweep.RunAsync(ct);
        var interview = await db.Interviews
            .FirstOrDefaultAsync(row => row.Id == interviewId, ct);
        if (interview is null)
        {
            return Failed<ReportView>(InterviewErrors.NotFound);
        }

        if (interview.Status != InterviewStatuses.Ended)
        {
            return Failed<ReportView>(InterviewErrors.ReportNotFound);
        }

        var latest = await LatestAsync(interviewId, ct);
        var now = clock.GetUtcNow();
        if (latest is null)
        {
            // The ended claim committed but the insert was lost: only this no-row case creates version 1.
            var created = await GenerateAsync(interview, ct);
            return Ok(await ViewAsync(created, interview, ct));
        }

        if (latest.Status == ReportStatuses.Pending)
        {
            if (now - latest.CreatedAt <= PendingRetryAfter)
            {
                return Failed<ReportView>(InterviewErrors.ReportNotFailed);
            }

            await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE interview_reports
                SET status = 'failed', updated_at = {now}
                WHERE id = {latest.Id} AND user_id = {db.RequireUserId()} AND status = 'pending'
                """,
                ct);
        }
        else if (latest.Status == ReportStatuses.Failed)
        {
            var answered = await db.InterviewTurns
                .AsNoTracking()
                .AnyAsync(
                    turn => turn.InterviewId == interviewId && turn.Answer != null && turn.Answer != "",
                    ct);
            if (!answered)
            {
                return Failed<ReportView>(InterviewErrors.ReportNotFailed);
            }
        }
        else
        {
            return Failed<ReportView>(InterviewErrors.ReportNotFailed);
        }

        // A concurrent retry may already have superseded the row we just failed.
        var current = await LatestAsync(interviewId, ct);
        if (current is not null
            && current.Version > latest.Version
            && current.Status is ReportStatuses.Pending or ReportStatuses.Completed)
        {
            return Ok(await ViewAsync(current, interview, ct));
        }

        var generated = await GenerateAsync(interview, ct);
        return Ok(await ViewAsync(generated, interview, ct));
    }

    public async Task<ReportView?> GetAsync(Guid interviewId, CancellationToken ct)
    {
        var interview = await db.Interviews
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == interviewId, ct);
        var report = await LatestAsync(interviewId, ct);
        return interview is null || report is null ? null : await ViewAsync(report, interview, ct);
    }

    private async Task<(InterviewReport Row, bool Claimed)> ClaimAsync(
        Guid interviewId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var maxVersion = await db.InterviewReports
            .Where(row => row.InterviewId == interviewId)
            .MaxAsync(row => (int?)row.Version, ct) ?? 0;
        var row = new InterviewReport
        {
            Id = Guid.NewGuid(),
            InterviewId = interviewId,
            Version = maxVersion + 1,
            Status = ReportStatuses.Pending,
            ModelId = gemini.ReasoningModelId,
            PromptVersion = ReportPrompts.PromptVersion,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.InterviewReports.Add(row);

        try
        {
            await db.SaveChangesAsync(ct);
            return (row, true);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            db.ChangeTracker.Clear();
            var winner = await LatestAsync(interviewId, ct);
            return (winner ?? row, false);
        }
    }

    private async Task<InterviewReport> FinishAsync(
        Interview interview,
        InterviewReport row,
        string status,
        string? reportJson,
        string? assessedLevel,
        bool coveragePartial,
        DateTimeOffset now,
        CancellationToken ct,
        string? modelId = null,
        IReadOnlyList<ReportRecommendationView>? recommendations = null)
    {
        if (status == ReportStatuses.Completed)
        {
            try
            {
                await using var transaction = await db.Database.BeginTransactionAsync(ct);
                // A late write may only land while its row is still pending and is the latest version (R6).
                var affected = await db.Database.ExecuteSqlAsync(
                    $"""
                    UPDATE interview_reports
                    SET status = {status}, report = {reportJson}::jsonb, assessed_level = {assessedLevel},
                        coverage_partial = {coveragePartial}, updated_at = {now},
                        model_id = COALESCE({modelId}, model_id)
                    WHERE id = {row.Id} AND user_id = {db.RequireUserId()}
                        AND status = 'pending'
                        AND version = (
                            SELECT MAX(version) FROM interview_reports WHERE interview_id = {interview.Id})
                    """,
                    ct);
                if (affected == 1)
                {
                    await recommendationWriter.RecordAsync(
                        interview,
                        recommendations ?? [],
                        now,
                        ct);
                    await RecordPointsAsync(transaction, interview.Id, reportJson, ct);
                }

                await transaction.CommitAsync(ct);
            }
            catch (Exception)
            {
                // Materialization failure rolls back the completion and marks the report failed so it can be retried.
                return await FinishAsync(
                    interview,
                    row,
                    ReportStatuses.Failed,
                    null,
                    null,
                    false,
                    now,
                    CancellationToken.None);
            }
        }
        else
        {
            // A late write may only land while its row is still pending and is the latest version (R6).
            await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE interview_reports
                SET status = {status}, report = {reportJson}::jsonb, assessed_level = {assessedLevel},
                    coverage_partial = {coveragePartial}, updated_at = {now},
                    model_id = COALESCE({modelId}, model_id)
                WHERE id = {row.Id} AND user_id = {db.RequireUserId()}
                    AND status = 'pending'
                    AND version = (
                        SELECT MAX(version) FROM interview_reports WHERE interview_id = {interview.Id})
                """,
                ct);
        }

        var latest = await LatestAsync(interview.Id, ct) ?? row;
        // Reconcile after the row write so eval and report spend is in actual_cost_php (R9).
        await budget.ReconcileAsync(interview, ct);
        return latest;
    }

    // Only the first completed report version reaches this: a completed report cannot be retried (R7).
    private async Task RecordPointsAsync(
        IDbContextTransaction transaction,
        Guid interviewId,
        string? reportJson,
        CancellationToken ct)
    {
        // Read again: the caller's row can be older than the end of the Interview.
        var interview = await db.Interviews.AsNoTracking().FirstOrDefaultAsync(row => row.Id == interviewId, ct);
        if (interview is not { Mode: InterviewModes.Interview, Status: InterviewStatuses.Ended, EndedAt: { } endedAt }
            || ReadOverall(reportJson) is not { } overall)
        {
            return;
        }

        var answered = await db.InterviewTurns
            .CountAsync(turn => turn.InterviewId == interviewId && !string.IsNullOrWhiteSpace(turn.Answer), ct);
        if (answered < LeaderboardRules.MinAnsweredTurns)
        {
            return;
        }

        await scoreEvents.TryRecordAsync(
            transaction,
            new ScoreEvent
            {
                CareerProfileKey = interview.CareerProfileKey,
                Source = ScoreSources.InterviewReport,
                SourceKey = interviewId.ToString(),
                InterviewId = interviewId,
                TargetLevel = interview.TargetLevel,
                Points = LeaderboardRules.InterviewPoints(overall),
                WeekStart = LeaderboardRules.WeekStart(endedAt),
                EarnedAt = endedAt,
            },
            ct);
    }

    private async Task<ReportSignalPointsView?> SignalPointsAsync(Guid interviewId, CancellationToken ct)
    {
        var earned = await db.ScoreEvents
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.InterviewId == interviewId, ct);
        if (earned is null)
        {
            return null;
        }

        var facts = await db.ScoreEvents
            .AsNoTracking()
            .Where(row => row.CareerProfileKey == earned.CareerProfileKey)
            .Select(row => new ScoreFact(row.Id, row.Source, row.TargetLevel, row.Points, row.WeekStart, row.EarnedAt))
            .ToListAsync(ct);
        return new ReportSignalPointsView(
            earned.Points,
            LeaderboardRules.CountedIds(facts).Contains(earned.Id),
            LeaderboardRules.TierReached(facts, earned.Id));
    }

    private async Task<ReportView> ViewAsync(
        InterviewReport report,
        Interview interview,
        CancellationToken ct)
    {
        JsonElement? document = null;
        if (report.Status == ReportStatuses.Completed && report.Report is not null)
        {
            using var parsed = JsonDocument.Parse(report.Report);
            document = parsed.RootElement.Clone();
        }

        return new ReportView(
            report.Id,
            report.InterviewId,
            report.Version,
            report.Status,
            report.AssessedLevel,
            report.CoveragePartial,
            document,
            await LoadEvaluationViewsAsync(report.InterviewId, ct),
            await ComparableAsync(interview, report, ct),
            report.CreatedAt,
            report.UpdatedAt,
            await SignalPointsAsync(report.InterviewId, ct),
            interview.Format);
    }

    // Comparables are read-time only: same profile, level, rubric and mode, and each interview's
    // latest report attempt must be completed with a numeric overall (R9).
    private async Task<IReadOnlyList<ComparableInterview>> ComparableAsync(
        Interview interview,
        InterviewReport latest,
        CancellationToken ct)
    {
        if (interview.Mode != InterviewModes.Interview
            || interview.TargetLevel == InterviewTargetLevels.AiAssessed
            || latest.Status != ReportStatuses.Completed)
        {
            return [];
        }

        var rows = await (
            from report in db.InterviewReports.AsNoTracking()
            join candidate in db.Interviews.AsNoTracking() on report.InterviewId equals candidate.Id
            where candidate.Status == InterviewStatuses.Ended
                && candidate.Id != interview.Id
                && candidate.CareerProfileKey == interview.CareerProfileKey
                && candidate.TargetLevel == interview.TargetLevel
                && candidate.RubricVersion == interview.RubricVersion
                && candidate.Mode == InterviewModes.Interview
                && candidate.EndedAt != null
            select new { Report = report, Candidate = candidate })
            .ToListAsync(ct);

        return ComparableRules.Select(
            interview.Id,
            interview.CareerProfileKey,
            interview.TargetLevel,
            interview.RubricVersion,
            interview.Format,
            rows.Select(row => new ComparableCandidate(
                row.Candidate.Id,
                row.Candidate.CareerProfileKey,
                row.Candidate.TargetLevel,
                row.Candidate.RubricVersion,
                row.Candidate.Mode,
                row.Report.Version,
                row.Report.Status,
                row.Candidate.EndedAt,
                ReadOverall(row.Report.Report),
                row.Candidate.Format)));
    }

    private static decimal? ReadOverall(string? report)
    {
        if (report is null)
        {
            return null;
        }

        try
        {
            using var parsed = JsonDocument.Parse(report);
            return parsed.RootElement.TryGetProperty("overall", out var overall)
                && overall.TryGetDecimal(out var value)
                    ? value
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<IReadOnlyList<ReportEvaluationView>> LoadEvaluationViewsAsync(
        Guid interviewId,
        CancellationToken ct)
    {
        var rows = await (
            from evaluation in db.AnswerEvaluations.AsNoTracking()
            join turn in db.InterviewTurns.AsNoTracking() on evaluation.TurnId equals turn.Id
            where evaluation.InterviewId == interviewId
            orderby turn.Sequence
            select new
            {
                Evaluation = evaluation,
                turn.Sequence,
                turn.Question,
                turn.CompetencyKey,
                turn.DesignStage,
                turn.AnswerBoard,
            }).ToListAsync(ct);
        var hintedTurnIds = await db.InterviewTurnHints
            .AsNoTracking()
            .Where(hint => hint.InterviewId == interviewId)
            .Select(hint => hint.TurnId)
            .Distinct()
            .ToListAsync(ct);
        var hinted = hintedTurnIds.ToHashSet();
        var checks = await db.ScoreChecks
            .AsNoTracking()
            .Where(check => check.InterviewId == interviewId)
            .ToDictionaryAsync(check => check.TurnId, ct);

        return rows
            .Select(row => Map(
                row.Evaluation,
                row.Sequence,
                row.Question,
                row.CompetencyKey,
                hinted.Contains(row.Evaluation.TurnId),
                checks.GetValueOrDefault(row.Evaluation.TurnId),
                row.DesignStage,
                row.AnswerBoard))
            .Where(view => view is not null)
            .Select(view => view!)
            .ToList();
    }

    private async Task<IReadOnlyList<EvaluationView>> LoadEvaluationsAsync(
        Guid interviewId,
        CancellationToken ct)
    {
        var rows = await (
            from evaluation in db.AnswerEvaluations.AsNoTracking()
            join turn in db.InterviewTurns.AsNoTracking() on evaluation.TurnId equals turn.Id
            where evaluation.InterviewId == interviewId
            orderby turn.Sequence
            select new { Evaluation = evaluation, turn.CompetencyKey }).ToListAsync(ct);

        return rows
            .Select(row => EvaluationView(row.Evaluation, row.CompetencyKey))
            .Where(view => view is not null)
            .Select(view => view!)
            .ToList();
    }

    private Task<InterviewReport?> LatestAsync(Guid interviewId, CancellationToken ct) =>
        db.InterviewReports
            .AsNoTracking()
            .Where(row => row.InterviewId == interviewId)
            .OrderByDescending(row => row.Version)
            .FirstOrDefaultAsync(ct);

    private static ReportEvaluationView? Map(
        AnswerEvaluation evaluation,
        int sequence,
        string question,
        string competencyKey,
        bool isHinted,
        ScoreCheck? check,
        string? stage,
        string? board)
    {
        var view = EvaluationView(evaluation, competencyKey);
        var scoreCheck = check is null ? null : ScoreCheckService.View(check);
        return view is null
            ? null
            : new ReportEvaluationView(
                view.TurnId,
                sequence,
                question,
                view.JudgedLevel,
                view.CompetencyKey,
                view.Dimensions,
                view.Strengths,
                view.Weaknesses,
                view.ImprovedAnswer,
                view.Directive,
                isHinted,
                view.Star,
                scoreCheck,
                scoreCheck?.FirstCheckOutdated ?? false,
                stage,
                DesignBoardRules.Read(board));
    }

    private static EvaluationView? EvaluationView(AnswerEvaluation evaluation, string competencyKey)
    {
        var scores = JsonSerializer.Deserialize<EvaluationScores>(evaluation.Scores, JsonOptions);
        if (scores is null)
        {
            return null;
        }

        var directive = evaluation.Directive is null
            ? EvaluationDirective.None
            : JsonSerializer.Deserialize<EvaluationDirective>(evaluation.Directive, JsonOptions)
                ?? EvaluationDirective.None;

        return new EvaluationView(
            evaluation.TurnId,
            evaluation.JudgedLevel,
            competencyKey,
            scores.Dimensions ?? [],
            scores.Strengths ?? [],
            scores.Weaknesses ?? [],
            scores.ImprovedAnswer ?? string.Empty,
            directive,
            scores.Star);
    }

    private InterviewPlan ParsePlan(string planJson)
    {
        try
        {
            var plan = Planner.Parse(planJson);
            if (plan.Competencies is null)
            {
                throw new JsonException("The plan has no competencies.");
            }

            return plan;
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException or NotSupportedException)
        {
            // A seeded or mid-migration row without a plan still produces a report with empty coverage.
            return new InterviewPlan(
                string.Empty,
                0,
                string.Empty,
                InterviewTargetLevels.Mid,
                InterviewTargetLevels.Mid,
                0,
                0,
                0,
                InterviewPlanner.PromptVersion,
                gemini.ReasoningModelId,
                new Dictionary<string, decimal>(StringComparer.Ordinal),
                new PlanDifficulty(InterviewTargetLevels.Junior, InterviewTargetLevels.Architect),
                new AdaptationRules(0, 0),
                []);
        }
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    private static DocumentOutcome<T> Ok<T>(T value) => new DocumentOutcome<T>.Ok(value);

    private static DocumentOutcome<T> Failed<T>((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(error.Status, error.Code, error.Detail);

    private sealed record EvaluationScores(
        IReadOnlyList<EvaluationDimension>? Dimensions,
        string[]? Strengths,
        string[]? Weaknesses,
        string? ImprovedAnswer,
        StarView? Star = null);
}
