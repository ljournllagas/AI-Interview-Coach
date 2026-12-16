using System.Text.Json;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.Settings;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Interviews;

public sealed class PracticeDrillService(
    AppDbContext db,
    SettingsService settings,
    TimeProvider clock)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<DocumentOutcome<PracticeDrillView>> CreateAsync(
        Guid interviewId,
        Guid turnId,
        CancellationToken ct)
    {
        var interview = await db.Interviews
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == interviewId, ct);
        if (interview is null)
        {
            return Failed<PracticeDrillView>(InterviewErrors.NotFound);
        }

        var turn = await db.InterviewTurns
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == turnId && row.InterviewId == interviewId, ct);
        if (turn is null)
        {
            return Failed<PracticeDrillView>(EvaluationErrors.TurnNotFound);
        }

        if (await settings.GetStateAsync(ct) != AiConsentState.Current)
        {
            return Failed<PracticeDrillView>(InterviewErrors.ConsentRequired);
        }

        var evaluation = await db.AnswerEvaluations
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.TurnId == turnId, ct);
        if (interview.Status != InterviewStatuses.Ended
            || string.IsNullOrWhiteSpace(turn.Answer)
            || evaluation is null)
        {
            return Failed<PracticeDrillView>(PracticeDrillErrors.SourceNotEligible);
        }

        var now = clock.GetUtcNow();
        var drill = new PracticeDrill
        {
            Id = Guid.NewGuid(),
            SourceInterviewId = interview.Id,
            SourceTurnId = turn.Id,
            CareerProfileId = interview.CareerProfileId,
            CareerProfileVersionId = interview.CareerProfileVersionId,
            Question = turn.Question,
            CompetencyKey = turn.CompetencyKey,
            QuestionType = turn.QuestionType,
            TargetLevel = interview.TargetLevel,
            JudgedLevel = evaluation.JudgedLevel,
            Status = PracticeDrillStatuses.Ready,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.PracticeDrills.Add(drill);
        await db.SaveChangesAsync(ct);

        return Ok(await ViewAsync(drill, ct));
    }

    public async Task<DocumentOutcome<PracticeDrillView>> ReadAsync(
        Guid id,
        CancellationToken ct)
    {
        var drill = await db.PracticeDrills
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == id, ct);
        if (drill is null)
        {
            return Failed<PracticeDrillView>(PracticeDrillErrors.NotFound);
        }

        return Ok(await ViewAsync(drill, ct));
    }

    private async Task<PracticeDrillView> ViewAsync(PracticeDrill drill, CancellationToken ct)
    {
        var sourceInterview = await db.Interviews
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == drill.SourceInterviewId, ct);
        var careerProfileKey = sourceInterview?.CareerProfileKey
            ?? await db.CareerProfiles
                .AsNoTracking()
                .Where(row => row.Id == drill.CareerProfileId)
                .Select(row => row.ProfileKey)
                .FirstOrDefaultAsync(ct)
            ?? string.Empty;
        var careerProfileDisplayName = await db.CareerProfileVersions
            .AsNoTracking()
            .Where(row => row.Id == drill.CareerProfileVersionId)
            .Select(row => row.DisplayName)
            .FirstOrDefaultAsync(ct) ?? string.Empty;
        var competencyDisplayName = await (
            from profileCompetency in db.ProfileCompetencies.AsNoTracking()
            join competency in db.CareerCompetencies.AsNoTracking()
                on profileCompetency.CompetencyId equals competency.Id
            where profileCompetency.CareerProfileVersionId == drill.CareerProfileVersionId
                && competency.CompetencyKey == drill.CompetencyKey
            select competency.DisplayName).FirstOrDefaultAsync(ct) ?? drill.CompetencyKey;

        PracticeDrillEvaluationView? evaluation = drill.Status != PracticeDrillStatuses.Evaluated
            || drill.Evaluation is null
            ? null
            : JsonSerializer.Deserialize<PracticeDrillEvaluationView>(drill.Evaluation, JsonOptions);
        PracticeDrillOriginalView? original = null;
        if (drill.Status == PracticeDrillStatuses.Evaluated)
        {
            var sourceTurn = await db.InterviewTurns
                .AsNoTracking()
                .FirstOrDefaultAsync(row => row.Id == drill.SourceTurnId, ct);
            var sourceEvaluation = await db.AnswerEvaluations
                .AsNoTracking()
                .FirstOrDefaultAsync(row => row.TurnId == drill.SourceTurnId, ct);
            var stored = sourceEvaluation is null
                ? null
                : JsonSerializer.Deserialize<StoredEvaluationScores>(sourceEvaluation.Scores, JsonOptions);
            if (sourceTurn is not null && stored is not null)
            {
                original = new PracticeDrillOriginalView(
                    sourceTurn.Answer ?? string.Empty,
                    new PracticeDrillEvaluationView(
                        stored.Dimensions ?? [],
                        stored.Strengths ?? [],
                        stored.Weaknesses ?? [],
                        stored.ImprovedAnswer ?? string.Empty));
            }
        }

        return new PracticeDrillView(
            drill.Id,
            drill.Status,
            drill.SourceInterviewId,
            drill.SourceTurnId,
            string.IsNullOrWhiteSpace(sourceInterview?.TargetRoleTitle)
                ? "Interview"
                : sourceInterview.TargetRoleTitle,
            careerProfileKey,
            careerProfileDisplayName,
            drill.CompetencyKey,
            competencyDisplayName,
            drill.Question,
            drill.QuestionType,
            drill.TargetLevel,
            drill.JudgedLevel,
            drill.Answer,
            drill.AnswerId,
            drill.AnsweredAt,
            drill.EvaluatedAt,
            evaluation,
            original,
            drill.CreatedAt,
            drill.UpdatedAt);
    }

    private static DocumentOutcome<T> Ok<T>(T value) => new DocumentOutcome<T>.Ok(value);

    private static DocumentOutcome<T> Failed<T>((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(error.Status, error.Code, error.Detail);

    private sealed record StoredEvaluationScores(
        IReadOnlyList<EvaluationDimension>? Dimensions,
        string[]? Strengths,
        string[]? Weaknesses,
        string? ImprovedAnswer);
}
