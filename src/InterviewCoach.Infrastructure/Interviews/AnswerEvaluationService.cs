using System.Text.Json;
using System.Text.Json.Serialization;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Diagnostics;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace InterviewCoach.Infrastructure.Interviews;

// One evaluation call per answered Turn in its own child scope, upserted by turn_id (R2/R3/R4).
public sealed class AnswerEvaluationService(IServiceScopeFactory scopes, IVoiceEventLog voiceLog, TimeProvider clock)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    // The stored directive keeps only the members that are set, matching the R2 shape.
    private static readonly JsonSerializerOptions DirectiveJsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public async Task<DocumentOutcome<TurnEvaluationResponse>> EvaluateAsync(
        Guid interviewId,
        Guid turnId,
        CancellationToken ct)
    {
        var startedAt = clock.GetUtcNow();
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ai = scope.ServiceProvider.GetRequiredService<IGenerativeAIProvider>();

        var interview = await db.Interviews
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == interviewId, ct);
        if (interview is null)
        {
            return Failed<TurnEvaluationResponse>(InterviewErrors.NotFound);
        }

        var voice = interview.Channel == InterviewChannels.Voice;
        void FailedEvaluation(string reason, string? errorName = null, string? message = null)
        {
            if (!voice)
            {
                return;
            }

            voiceLog.Write(
                "api",
                "warning",
                "voice.api.evaluation.failed",
                new
                {
                    interviewId,
                    turnId,
                    reason,
                    errorName,
                    message,
                    latencyMs = (int)(clock.GetUtcNow() - startedAt).TotalMilliseconds,
                },
                timestamp: clock.GetUtcNow());
        }

        var turn = await db.InterviewTurns
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == turnId && row.InterviewId == interviewId, ct);
        if (turn is null)
        {
            FailedEvaluation("turn_not_found");
            return Failed<TurnEvaluationResponse>(EvaluationErrors.TurnNotFound);
        }

        if (string.IsNullOrWhiteSpace(turn.Answer))
        {
            FailedEvaluation("turn_not_answered");
            return Failed<TurnEvaluationResponse>(EvaluationErrors.TurnNotAnswered);
        }

        var rubric = await RubricSnapshot.LoadAsync(db, interview.CareerProfileVersionId, ct);
        if (rubric is null)
        {
            FailedEvaluation("rubric_missing");
            return Failed<TurnEvaluationResponse>(EvaluationErrors.AiOutputInvalid);
        }

        var judgedLevel = interview.TargetLevel == InterviewTargetLevels.AiAssessed
            ? InterviewTargetLevels.Mid
            : interview.StartingLevel;

        EvaluationModel model;
        string modelId;
        try
        {
            var result = await ai.GenerateStructuredAsync<EvaluationModel>(
                new StructuredRequest(
                    EvaluationPrompts.OperationId(interview.Id, turn.Id),
                    TaskAliases.TextReasoning,
                    EvaluationPrompts.SystemInstruction,
                    EvaluationPrompts.UserContent(new EvaluationPromptInput(
                        turn.Question,
                        turn.Answer,
                        turn.CompetencyKey,
                        turn.QuestionType,
                        interview.TargetLevel,
                        judgedLevel,
                        rubric)),
                    EvaluationPrompts.SchemaJson,
                    interview.Id),
                ct);
            model = result.Value;
            modelId = result.ModelId;
        }
        catch (AiException error)
        {
            FailedEvaluation("ai_provider_error", error.GetType().Name, error.Message);
            return new DocumentOutcome<TurnEvaluationResponse>.AiFailed(error);
        }

        var view = EvaluationValidation.Normalize(model, rubric, turn.Id, turn.CompetencyKey, judgedLevel);
        if (view is null)
        {
            // Zero usable dimensions: no row, so the retry route can run it again (R2/R4).
            FailedEvaluation("ai_output_invalid");
            return Failed<TurnEvaluationResponse>(EvaluationErrors.AiOutputInvalid);
        }

        var now = clock.GetUtcNow();
        var evaluation = await db.AnswerEvaluations
            .FirstOrDefaultAsync(row => row.TurnId == turn.Id, ct);
        if (evaluation is null)
        {
            evaluation = new AnswerEvaluation
            {
                Id = Guid.NewGuid(),
                InterviewId = interview.Id,
                TurnId = turn.Id,
                CreatedAt = now,
            };
            db.AnswerEvaluations.Add(evaluation);
        }

        evaluation.JudgedLevel = view.JudgedLevel;
        evaluation.RubricVersion = rubric.RubricVersion;
        evaluation.Scores = JsonSerializer.Serialize(
            new EvaluationScores(view.Dimensions, view.Strengths, view.Weaknesses, view.ImprovedAnswer),
            JsonOptions);
        evaluation.Directive = JsonSerializer.Serialize(view.Directive, DirectiveJsonOptions);
        evaluation.ModelId = modelId;
        evaluation.PromptVersion = EvaluationPrompts.PromptVersion;
        evaluation.UpdatedAt = now;

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // A concurrent evaluation won the turn_id insert; replace its values with this run.
            db.ChangeTracker.Clear();
            var existing = await db.AnswerEvaluations.SingleAsync(row => row.TurnId == turn.Id, ct);
            existing.JudgedLevel = view.JudgedLevel;
            existing.RubricVersion = rubric.RubricVersion;
            existing.Scores = JsonSerializer.Serialize(
                new EvaluationScores(view.Dimensions, view.Strengths, view.Weaknesses, view.ImprovedAnswer),
                JsonOptions);
            existing.Directive = JsonSerializer.Serialize(view.Directive, DirectiveJsonOptions);
            existing.ModelId = modelId;
            existing.PromptVersion = EvaluationPrompts.PromptVersion;
            existing.UpdatedAt = now;
            await db.SaveChangesAsync(ct);
        }

        if (voice)
        {
            voiceLog.Write(
                "api",
                "info",
                "voice.api.evaluation.completed",
                new
                {
                    interviewId,
                    turnId,
                    modelId,
                    judgedLevel = view.JudgedLevel,
                    dimensionCount = view.Dimensions?.Count ?? 0,
                    latencyMs = (int)(clock.GetUtcNow() - startedAt).TotalMilliseconds,
                },
                timestamp: clock.GetUtcNow());
        }

        return Ok(new TurnEvaluationResponse(
            TurnEvaluationResponse.Recorded,
            interview.Status == InterviewStatuses.Ended ? view : null));
    }

    public async Task<EvaluationView?> GetAsync(Guid turnId, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var evaluation = await db.AnswerEvaluations
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.TurnId == turnId, ct);
        if (evaluation is null)
        {
            return null;
        }

        var competencyKey = await db.InterviewTurns
            .AsNoTracking()
            .Where(turn => turn.Id == turnId)
            .Select(turn => turn.CompetencyKey)
            .FirstOrDefaultAsync(ct) ?? string.Empty;

        return View(evaluation, competencyKey);
    }

    public async Task<EvaluationDirective?> LatestDirectiveAsync(
        Guid interviewId,
        int maxSequence,
        CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var directive = await (
            from evaluation in db.AnswerEvaluations.AsNoTracking()
            join turn in db.InterviewTurns.AsNoTracking() on evaluation.TurnId equals turn.Id
            where evaluation.InterviewId == interviewId
                && turn.Sequence <= maxSequence
                && evaluation.Directive != null
            orderby turn.Sequence descending
            select evaluation.Directive).FirstOrDefaultAsync(ct);

        return directive is null
            ? null
            : JsonSerializer.Deserialize<EvaluationDirective>(directive, JsonOptions);
    }

    private static EvaluationView? View(AnswerEvaluation evaluation, string competencyKey)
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
            directive);
    }

    private static DocumentOutcome<T> Ok<T>(T value) => new DocumentOutcome<T>.Ok(value);

    private static DocumentOutcome<T> Failed<T>((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(error.Status, error.Code, error.Detail);

    private sealed record EvaluationScores(
        IReadOnlyList<EvaluationDimension>? Dimensions,
        string[]? Strengths,
        string[]? Weaknesses,
        string? ImprovedAnswer);
}
