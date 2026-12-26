using System.Text.Json;
using System.Text.Json.Serialization;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Diagnostics;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.Progress;
using InterviewCoach.Infrastructure.DesignProblems;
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

        var judgedLevel = interview.TargetLevel != InterviewTargetLevels.AiAssessed
            ? interview.StartingLevel
            : interview.Channel == InterviewChannels.Text
                ? await EvaluationLevelProgression.AiAssessedLevelAsync(db, interview.Id, turn.Sequence, ct)
                : InterviewTargetLevels.Mid;

        var (prompt, skillIdsByKey) = await BuildPromptInputAsync(db, interview, turn, rubric, judgedLevel, ct);
        var askStar = prompt.AskStar;
        EvaluationModel model;
        string modelId;
        try
        {
            var result = await ai.GenerateStructuredAsync<EvaluationModel>(
                new StructuredRequest(
                    EvaluationPrompts.OperationId(interview.Id, turn.Id),
                    TaskAliases.TextReasoning,
                    EvaluationPrompts.SystemInstruction,
                    EvaluationPrompts.UserContent(prompt),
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

        var view = EvaluationValidation.Normalize(model, rubric, turn.Id, turn.CompetencyKey, judgedLevel, askStar);
        if (view is null)
        {
            // Zero usable dimensions: no row, so the retry route can run it again (R2/R4).
            FailedEvaluation("ai_output_invalid");
            return Failed<TurnEvaluationResponse>(EvaluationErrors.AiOutputInvalid);
        }

        var normalizedAssessments = EvaluationValidation.NormalizeSkillAssessments(model, prompt.MappedSkills);
        var now = clock.GetUtcNow();

        // Each Turn's evaluation row serializes re-evaluations; a first insert still races on the unique index.
        const int maxAttempts = 3;
        for (var attempt = 0; ; attempt++)
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var evaluation = await db.AnswerEvaluations
                .FromSqlInterpolated(
                    $"SELECT * FROM answer_evaluations WHERE turn_id = {turn.Id} AND user_id = {db.RequireUserId()} FOR UPDATE")
                .FirstOrDefaultAsync(ct);
            await db.SkillAssessments
                .Where(assessment => assessment.TurnId == turn.Id && assessment.Source == "ai")
                .ExecuteDeleteAsync(ct);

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

            ApplyEvaluation(evaluation, view, rubric, modelId, now);
            AddSkillAssessments(
                db,
                interview,
                turn,
                normalizedAssessments,
                skillIdsByKey,
                now);

            try
            {
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                break;
            }
            catch (DbUpdateException exception) when (IsUniqueViolation(exception) && attempt < maxAttempts - 1)
            {
                await transaction.RollbackAsync(ct);
            }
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

    // A score check must send the same prompt as the evaluation, so both build it here.
    internal static async Task<(EvaluationPromptInput Input, IReadOnlyDictionary<string, Guid> SkillIdsByKey)>
        BuildPromptInputAsync(
            AppDbContext db,
            Interview interview,
            InterviewTurn turn,
            RubricSnapshot rubric,
            string judgedLevel,
            CancellationToken ct)
    {
        var mappedSkillRows = await (
            from profileCompetency in db.ProfileCompetencies.AsNoTracking()
            join mapping in db.ProfileCompetencySkills.AsNoTracking()
                on profileCompetency.Id equals mapping.ProfileCompetencyId
            join skill in db.SkillCatalog.AsNoTracking()
                on mapping.SkillId equals skill.Id
            where profileCompetency.CareerProfileVersionId == interview.CareerProfileVersionId
                && profileCompetency.Competency.CompetencyKey == turn.CompetencyKey
            orderby skill.SkillKey
            select new { skill.Id, skill.SkillKey, skill.DisplayName }).ToListAsync(ct);
        var mappedSkills = mappedSkillRows
            .Select(row => new MappedSkill(row.SkillKey, row.DisplayName))
            .ToList();
        var skillIdsByKey = mappedSkillRows.ToDictionary(
            row => row.SkillKey,
            row => row.Id,
            StringComparer.Ordinal);

        var competencyRows = await db.ProfileCompetencies
            .AsNoTracking()
            .Where(profileCompetency =>
                profileCompetency.CareerProfileVersionId == interview.CareerProfileVersionId
                && profileCompetency.Competency.CompetencyKey == turn.CompetencyKey)
            .Select(profileCompetency => new
            {
                profileCompetency.Competency.Description,
                profileCompetency.LevelExpectations,
            })
            .ToListAsync(ct);
        var competencyGuidance = competencyRows.FirstOrDefault();
        var competencyDescription = competencyGuidance?.Description?.Trim() ?? string.Empty;
        var levelExpectation = ProfileCompetencyGuidance.ExpectationFor(
            ProfileCompetencyGuidance.ParseLevelExpectations(competencyGuidance?.LevelExpectations),
            judgedLevel);

        var hintRows = await db.InterviewTurnHints
            .AsNoTracking()
            .Where(hint => hint.TurnId == turn.Id)
            .OrderBy(hint => hint.Level)
            .ThenBy(hint => hint.CreatedAt)
            .ThenBy(hint => hint.Id)
            .Select(hint => new { hint.Level, hint.Text })
            .ToListAsync(ct);
        var hints = hintRows
            .Select(hint => new EvaluationPromptHint(hint.Level, hint.Text))
            .ToList();

        var askStar = BehavioralThemes.AsksStar(turn.QuestionType, turn.IsFollowUp, turn.CompetencyKey);

        return (
            new EvaluationPromptInput(
                turn.Question,
                turn.Answer!,
                turn.CompetencyKey,
                turn.QuestionType,
                interview.TargetLevel,
                judgedLevel,
                rubric,
                mappedSkills,
                competencyDescription,
                levelExpectation,
                hints,
                askStar,
                DesignContexts.For(interview, turn),
                DesignBoardText.Of(turn.AnswerBoard)),
            skillIdsByKey);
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

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    private static void ApplyEvaluation(
        AnswerEvaluation evaluation,
        EvaluationView view,
        RubricSnapshot rubric,
        string modelId,
        DateTimeOffset now)
    {
        evaluation.JudgedLevel = view.JudgedLevel;
        evaluation.RubricVersion = rubric.RubricVersion;
        evaluation.Scores = JsonSerializer.Serialize(
            new EvaluationScores(view.Dimensions, view.Strengths, view.Weaknesses, view.ImprovedAnswer, view.Star),
            JsonOptions);
        evaluation.Directive = JsonSerializer.Serialize(view.Directive, DirectiveJsonOptions);
        evaluation.ModelId = modelId;
        evaluation.PromptVersion = EvaluationPrompts.PromptVersion;
        evaluation.UpdatedAt = now;
    }

    private static void AddSkillAssessments(
        AppDbContext db,
        Interview interview,
        InterviewTurn turn,
        IReadOnlyList<NormalizedSkillAssessment> assessments,
        IReadOnlyDictionary<string, Guid> skillIdsByKey,
        DateTimeOffset now)
    {
        foreach (var assessment in assessments)
        {
            if (!skillIdsByKey.TryGetValue(assessment.SkillKey, out var skillId))
            {
                continue;
            }

            db.SkillAssessments.Add(new SkillAssessment
            {
                Id = Guid.NewGuid(),
                InterviewId = interview.Id,
                TurnId = turn.Id,
                CareerProfileId = interview.CareerProfileId,
                SkillId = skillId,
                CompetencyKey = turn.CompetencyKey,
                Source = "ai",
                Proficiency = assessment.Proficiency,
                Confidence = assessment.Confidence,
                Evidence = assessment.Evidence,
                Explanation = null,
                AssessedAt = now,
                CreatedAt = now,
            });
        }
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
            directive,
            scores.Star);
    }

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
