using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.Settings;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.Infrastructure.Interviews;

public sealed class PracticeDrillService(
    AppDbContext db,
    IServiceScopeFactory scopes,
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

    public async Task<DocumentOutcome<PracticeDrillView>> AnswerAsync(
        Guid id,
        AnswerInput input,
        CancellationToken ct)
    {
        if (!Guid.TryParse(input.AnswerId, out var answerId))
        {
            return Invalid<PracticeDrillView>("answerId", "Provide an answer id.");
        }

        var drill = await db.PracticeDrills
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == id, ct);
        if (drill is null)
        {
            return Failed<PracticeDrillView>(PracticeDrillErrors.NotFound);
        }

        if (drill.AnswerId == answerId)
        {
            return Ok(await ViewAsync(drill, ct));
        }

        if (drill.AnswerId is not null || drill.Answer is not null)
        {
            return Failed<PracticeDrillView>(PracticeDrillErrors.AlreadyAnswered);
        }

        var text = input.Text?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > 20_000)
        {
            return Invalid<PracticeDrillView>("text", "Write between 1 and 20,000 characters.");
        }

        var now = clock.GetUtcNow();
        var affected = await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE practice_drills
            SET answer = {text}, answer_id = {answerId}, answered_at = {now},
                updated_at = {now}, status = 'answered'
            WHERE id = {id} AND status = 'ready' AND answer IS NULL AND answer_id IS NULL
            """,
            ct);
        if (affected == 0)
        {
            var current = await db.PracticeDrills
                .AsNoTracking()
                .FirstOrDefaultAsync(row => row.Id == id, ct);
            if (current is null)
            {
                return Failed<PracticeDrillView>(PracticeDrillErrors.NotFound);
            }

            return current.AnswerId == answerId
                ? Ok(await ViewAsync(current, ct))
                : Failed<PracticeDrillView>(PracticeDrillErrors.AlreadyAnswered);
        }

        return await EvaluateLockedAsync(id, ct);
    }

    public Task<DocumentOutcome<PracticeDrillView>> EvaluateAsync(
        Guid id,
        CancellationToken ct) =>
        EvaluateLockedAsync(id, ct);

    public static string OperationId(Guid drillId, Guid answerId) =>
        $"practice-drill:{drillId}:eval:{answerId}:gen:{Guid.NewGuid().ToString("N")[..8]}";

    private async Task<DocumentOutcome<PracticeDrillView>> EvaluateLockedAsync(
        Guid id,
        CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.ChangeTracker.Clear();
        var drill = await db.PracticeDrills
            .FromSqlInterpolated($"SELECT * FROM practice_drills WHERE id = {id} FOR UPDATE")
            .FirstOrDefaultAsync(ct);
        if (drill is null)
        {
            await transaction.RollbackAsync(ct);
            return Failed<PracticeDrillView>(PracticeDrillErrors.NotFound);
        }

        if (drill.Status == PracticeDrillStatuses.Evaluated)
        {
            var current = await ViewAsync(drill, ct);
            await transaction.RollbackAsync(ct);
            return Ok(current);
        }

        if (drill.Status != PracticeDrillStatuses.Answered
            || drill.Answer is null
            || drill.AnswerId is null)
        {
            await transaction.RollbackAsync(ct);
            return Failed<PracticeDrillView>(PracticeDrillErrors.NotAnswered);
        }

        var rubric = await RubricSnapshot.LoadAsync(db, drill.CareerProfileVersionId, ct);
        if (rubric is null)
        {
            await transaction.RollbackAsync(ct);
            return Failed<PracticeDrillView>(EvaluationErrors.AiOutputInvalid);
        }

        var mappedSkillRows = await (
            from profileCompetency in db.ProfileCompetencies.AsNoTracking()
            join mapping in db.ProfileCompetencySkills.AsNoTracking()
                on profileCompetency.Id equals mapping.ProfileCompetencyId
            join skill in db.SkillCatalog.AsNoTracking()
                on mapping.SkillId equals skill.Id
            where profileCompetency.CareerProfileVersionId == drill.CareerProfileVersionId
                && profileCompetency.Competency.CompetencyKey == drill.CompetencyKey
            orderby skill.SkillKey
            select new { skill.SkillKey, skill.DisplayName }).ToListAsync(ct);
        var mappedSkills = mappedSkillRows
            .Select(row => new MappedSkill(row.SkillKey, row.DisplayName))
            .ToList();

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var ai = scope.ServiceProvider.GetRequiredService<IGenerativeAIProvider>();
            var result = await ai.GenerateStructuredAsync<EvaluationModel>(
                new StructuredRequest(
                    OperationId(drill.Id, drill.AnswerId.Value),
                    TaskAliases.TextReasoning,
                    EvaluationPrompts.SystemInstruction,
                    EvaluationPrompts.UserContent(new EvaluationPromptInput(
                        drill.Question,
                        drill.Answer,
                        drill.CompetencyKey,
                        drill.QuestionType,
                        drill.TargetLevel,
                        drill.JudgedLevel,
                        rubric,
                        mappedSkills)),
                    EvaluationPrompts.SchemaJson,
                    InterviewId: null),
                ct);
            var normalized = EvaluationValidation.Normalize(
                result.Value,
                rubric,
                drill.Id,
                drill.CompetencyKey,
                drill.JudgedLevel);
            if (normalized is null)
            {
                await transaction.RollbackAsync(ct);
                return Failed<PracticeDrillView>(EvaluationErrors.AiOutputInvalid);
            }

            var now = clock.GetUtcNow();
            drill.Evaluation = JsonSerializer.Serialize(
                new PracticeDrillEvaluationView(
                    normalized.Dimensions,
                    normalized.Strengths,
                    normalized.Weaknesses,
                    normalized.ImprovedAnswer),
                JsonOptions);
            drill.ModelId = result.ModelId;
            drill.PromptVersion = EvaluationPrompts.PromptVersion;
            drill.EvaluatedAt = now;
            drill.UpdatedAt = now;
            drill.Status = PracticeDrillStatuses.Evaluated;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Ok(await ViewAsync(drill, ct));
        }
        catch (AiException error)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            return new DocumentOutcome<PracticeDrillView>.AiFailed(error);
        }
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

    private static DocumentOutcome<T> Invalid<T>(string field, string message) =>
        new DocumentOutcome<T>.Invalid(new Dictionary<string, string[]> { [field] = [message] });

    private sealed record StoredEvaluationScores(
        IReadOnlyList<EvaluationDimension>? Dimensions,
        string[]? Strengths,
        string[]? Weaknesses,
        string? ImprovedAnswer);
}
