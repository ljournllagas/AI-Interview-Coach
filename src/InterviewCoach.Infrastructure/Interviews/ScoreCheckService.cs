using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InterviewCoach.Infrastructure.Interviews;

// One second grading per Turn. It writes score_checks only and no log line.
public sealed class ScoreCheckService(AppDbContext db, IGenerativeAIProvider ai, TimeProvider clock)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly string[] Reasons = ["too_low", "too_high", "not_what_i_said", "other"];

    public async Task<DocumentOutcome<ScoreCheckView>> CreateAsync(
        Guid interviewId,
        Guid turnId,
        ScoreCheckInput? input,
        CancellationToken ct)
    {
        var interview = await db.Interviews.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == interviewId, ct);
        if (interview is null)
        {
            return Failed(InterviewErrors.NotFound);
        }

        var turn = await db.InterviewTurns.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == turnId && row.InterviewId == interviewId, ct);
        if (turn is null)
        {
            return Failed(EvaluationErrors.TurnNotFound);
        }

        if (input?.Reason is not { } reason || !Reasons.Contains(reason))
        {
            return new DocumentOutcome<ScoreCheckView>.Invalid(new Dictionary<string, string[]>
            {
                ["reason"] = ["Choose a reason from the list."],
            });
        }

        if (await StoredAsync(turn.Id, ct) is { } existing)
        {
            return new DocumentOutcome<ScoreCheckView>.Ok(View(existing));
        }

        var evaluation = await db.AnswerEvaluations.AsNoTracking()
            .FirstOrDefaultAsync(row => row.TurnId == turn.Id, ct);
        var reportStatus = await db.InterviewReports.AsNoTracking()
            .Where(row => row.InterviewId == interview.Id)
            .OrderByDescending(row => row.Version)
            .Select(row => row.Status)
            .FirstOrDefaultAsync(ct);
        var first = evaluation is null
            ? null
            : JsonSerializer.Deserialize<StoredScores>(evaluation.Scores, JsonOptions);
        if (interview.Status != InterviewStatuses.Ended
            || reportStatus != ReportStatuses.Completed
            || evaluation is null
            || first?.Dimensions is not { Count: > 0 })
        {
            return Failed(ScoreCheckErrors.Unavailable);
        }

        var rubric = await RubricSnapshot.LoadAsync(db, interview.CareerProfileVersionId, ct);
        if (rubric is null)
        {
            return Failed(EvaluationErrors.AiOutputInvalid);
        }

        var (prompt, _) = await AnswerEvaluationService.BuildPromptInputAsync(
            db, interview, turn, rubric, evaluation.JudgedLevel, ct);
        StructuredResult<EvaluationModel> result;
        try
        {
            result = await ai.GenerateStructuredAsync<EvaluationModel>(
                new StructuredRequest(
                    $"interview:{interview.Id}:score-check:{turn.Id}:gen:{Guid.NewGuid().ToString("N")[..8]}",
                    TaskAliases.TextReasoning,
                    EvaluationPrompts.SystemInstruction,
                    EvaluationPrompts.UserContent(prompt),
                    EvaluationPrompts.SchemaJson,
                    interview.Id),
                ct);
        }
        catch (AiException error)
        {
            return new DocumentOutcome<ScoreCheckView>.AiFailed(error);
        }

        var view = EvaluationValidation.Normalize(
            result.Value, rubric, turn.Id, turn.CompetencyKey, evaluation.JudgedLevel, prompt.AskStar);
        if (view is null)
        {
            return Failed(EvaluationErrors.AiOutputInvalid);
        }

        var second = new StoredScores(view.Dimensions, view.Strengths, view.Weaknesses);
        var (firstOverall, secondOverall, agreement) = ScoreCheckRules.Compare(
            first.Dimensions,
            second.Dimensions!,
            rubric.Dimensions.ToDictionary(item => item.Key, item => item.Weight, StringComparer.Ordinal));
        var check = new ScoreCheck
        {
            Id = Guid.NewGuid(),
            InterviewId = interview.Id,
            TurnId = turn.Id,
            Reason = reason,
            FirstScores = JsonSerializer.Serialize(first, JsonOptions),
            SecondScores = JsonSerializer.Serialize(second, JsonOptions),
            FirstModelId = evaluation.ModelId,
            FirstPromptVersion = evaluation.PromptVersion,
            FirstOverall = firstOverall,
            SecondOverall = secondOverall,
            Agreement = agreement,
            ModelId = result.ModelId,
            PromptVersion = EvaluationPrompts.PromptVersion,
            CreatedAt = clock.GetUtcNow(),
        };
        db.ScoreChecks.Add(check);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // A parallel request stored its result first; that one is the check.
            db.Entry(check).State = EntityState.Detached;
        }

        // Read back, so every caller gets the stored values (the database rounds the timestamp).
        return new DocumentOutcome<ScoreCheckView>.Ok(View((await StoredAsync(turn.Id, ct))!));
    }

    internal static ScoreCheckView View(ScoreCheck check) => new(
        check.TurnId,
        check.Reason,
        Side(check.FirstScores, check.FirstOverall),
        Side(check.SecondScores, check.SecondOverall),
        check.Agreement,
        check.CreatedAt,
        check.FirstPromptVersion != check.PromptVersion || check.FirstModelId != check.ModelId);

    private static ScoreCheckSide Side(string json, decimal? overall)
    {
        var scores = JsonSerializer.Deserialize<StoredScores>(json, JsonOptions)!;
        return new ScoreCheckSide(scores.Dimensions ?? [], scores.Strengths ?? [], scores.Weaknesses ?? [], overall);
    }

    private Task<ScoreCheck?> StoredAsync(Guid turnId, CancellationToken ct) =>
        db.ScoreChecks.AsNoTracking().FirstOrDefaultAsync(row => row.TurnId == turnId, ct);

    private static DocumentOutcome<ScoreCheckView> Failed((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<ScoreCheckView>.Failed(error.Status, error.Code, error.Detail);

    private sealed record StoredScores(
        IReadOnlyList<EvaluationDimension>? Dimensions,
        string[]? Strengths,
        string[]? Weaknesses);
}
