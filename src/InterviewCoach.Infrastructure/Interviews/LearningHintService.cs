using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Application.Settings;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.Settings;
using InterviewCoach.Infrastructure.DesignProblems;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InterviewCoach.Infrastructure.Interviews;

// One progressive hint request for the current unanswered text Learning Mode Turn.
public sealed class LearningHintService(
    AppDbContext db,
    IGenerativeAIProvider ai,
    InterviewBudget budget,
    InterviewSweep sweep,
    IAiConsentReader consent,
    TimeProvider clock)
{
    private const string TextLearningOnly = "Hints are only available in text Learning Mode.";
    private const string NotActive = "This interview isn't active.";
    private const string CurrentUnansweredOnly = "Hints are only available for the current unanswered question.";
    private const string CapReached = "This question already has the maximum of 3 hints.";
    private const string AnotherHintAdded = "Another hint was just added. Try again.";

    private static readonly InterviewPlanner Planner = new();

    public async Task<DocumentOutcome<InterviewEnvelope>> HintAsync(
        Guid interviewId,
        Guid turnId,
        HintInput? input,
        CancellationToken ct)
    {
        if (!Guid.TryParse(input?.HintId, out var hintId))
        {
            return Invalid<InterviewEnvelope>("hintId", "Provide a hint request id.");
        }

        await sweep.RunAsync(ct);

        var interview = await db.Interviews.FirstOrDefaultAsync(row => row.Id == interviewId, ct);
        if (interview is null)
        {
            return Failed<InterviewEnvelope>(InterviewErrors.NotFound);
        }

        var turn = await db.InterviewTurns
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == turnId && row.InterviewId == interviewId, ct);
        if (turn is null)
        {
            return Failed<InterviewEnvelope>(EvaluationErrors.TurnNotFound);
        }

        var replay = await db.InterviewTurnHints
            .AsNoTracking()
            .AnyAsync(hint => hint.TurnId == turnId && hint.HintId == hintId, ct);
        if (replay)
        {
            return Ok(await EnvelopeAsync(interview, ct));
        }

        if (interview.Mode != InterviewModes.Learning || interview.Channel != InterviewChannels.Text)
        {
            return InvalidState<InterviewEnvelope>(TextLearningOnly);
        }

        if (interview.Status != InterviewStatuses.Active)
        {
            return InvalidState<InterviewEnvelope>(NotActive);
        }

        var newest = await db.InterviewTurns
            .AsNoTracking()
            .Where(row => row.InterviewId == interviewId)
            .OrderByDescending(row => row.Sequence)
            .FirstOrDefaultAsync(ct);
        if (newest is null || newest.Id != turnId || !string.IsNullOrWhiteSpace(turn.Answer))
        {
            return InvalidState<InterviewEnvelope>(CurrentUnansweredOnly);
        }

        var existingHints = await db.InterviewTurnHints
            .AsNoTracking()
            .Where(hint => hint.TurnId == turnId)
            .OrderBy(hint => hint.Level)
            .ThenBy(hint => hint.CreatedAt)
            .ThenBy(hint => hint.Id)
            .ToListAsync(ct);
        if (existingHints.Count >= HintPrompts.MaxHintsPerTurn)
        {
            return InvalidState<InterviewEnvelope>(CapReached);
        }

        if (await consent.GetStateAsync(ct) != AiConsentState.Current)
        {
            return Failed<InterviewEnvelope>(InterviewErrors.ConsentRequired);
        }

        var level = existingHints.Count + 1;
        var guidedLevel = interview.TargetLevel != InterviewTargetLevels.AiAssessed
            ? interview.StartingLevel
            : await EvaluationLevelProgression.AiAssessedLevelAsync(db, interview.Id, turn.Sequence, ct);

        var competencyDisplayName = string.Empty;
        try
        {
            var plan = Planner.Parse(interview.Plan);
            competencyDisplayName = plan.Competencies?
                .FirstOrDefault(competency => competency.Key == turn.CompetencyKey)?
                .DisplayName ?? string.Empty;
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException)
        {
            // A missing or malformed stored plan still yields a usable hint without a display name.
        }

        // A behavioral key is not a plan competency.
        if (competencyDisplayName.Length == 0)
        {
            competencyDisplayName = BehavioralThemes.DisplayName(turn.CompetencyKey) ?? string.Empty;
        }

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
            guidedLevel);

        var previousTurnRows = await db.InterviewTurns
            .AsNoTracking()
            .Where(row => row.InterviewId == interviewId && row.Sequence < turn.Sequence)
            .OrderBy(row => row.Sequence)
            .Select(row => new { row.Sequence, row.Question, row.Answer })
            .ToListAsync(ct);
        var previousTurns = previousTurnRows
            .Select(row => new TurnPromptTurn(row.Sequence, row.Question, row.Answer))
            .ToList();
        var previousHints = existingHints
            .Select(hint => new HintPromptTurn(hint.Level, hint.Text))
            .ToList();
        var codeQuestion = CodingExerciseTemplates.RequiresStaticReview(turn.QuestionType, turn.Question, string.Empty);

        HintModel model;
        string modelId;
        try
        {
            var result = await ai.GenerateStructuredAsync<HintModel>(
                new StructuredRequest(
                    HintPrompts.OperationId(interview.Id, turn.Id, level),
                    TaskAliases.TextReasoning,
                    HintPrompts.SystemInstruction,
                    HintPrompts.UserContent(new HintPromptInput(
                        turn.Question,
                        turn.QuestionType,
                        turn.IsFollowUp,
                        turn.CompetencyKey,
                        competencyDisplayName,
                        interview.TargetLevel,
                        guidedLevel,
                        competencyDescription,
                        levelExpectation,
                        previousTurns,
                        previousHints,
                        level,
                        codeQuestion,
                        DesignContexts.For(interview, turn))),
                    HintPrompts.SchemaJson,
                    interview.Id),
                ct);
            model = result.Value;
            modelId = result.ModelId;
        }
        catch (AiException error)
        {
            return new DocumentOutcome<InterviewEnvelope>.AiFailed(error);
        }

        var normalized = HintValidation.Normalize(model);
        if (normalized is null)
        {
            return Failed<InterviewEnvelope>(EvaluationErrors.AiOutputInvalid);
        }

        var now = clock.GetUtcNow();
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            await db.Database.ExecuteSqlAsync(
                $"SELECT 1 FROM interview_turns WHERE id = {turnId} AND interview_id = {interviewId} AND user_id = {db.RequireUserId()} FOR UPDATE",
                ct);
            await db.Database.ExecuteSqlAsync(
                $"SELECT 1 FROM interviews WHERE id = {interviewId} AND user_id = {db.RequireUserId()} FOR UPDATE",
                ct);
            db.ChangeTracker.Clear();

            var lockedInterview = await db.Interviews
                .FirstOrDefaultAsync(row => row.Id == interviewId, ct);
            if (lockedInterview is null)
            {
                await transaction.RollbackAsync(ct);
                return Failed<InterviewEnvelope>(InterviewErrors.NotFound);
            }

            var duplicate = await db.InterviewTurnHints
                .AsNoTracking()
                .AnyAsync(hint => hint.TurnId == turnId && hint.HintId == hintId, ct);
            if (duplicate)
            {
                await transaction.RollbackAsync(ct);
                return Ok(await EnvelopeAsync(lockedInterview, ct));
            }

            if (lockedInterview.Mode != InterviewModes.Learning || lockedInterview.Channel != InterviewChannels.Text)
            {
                await transaction.RollbackAsync(ct);
                return InvalidState<InterviewEnvelope>(TextLearningOnly);
            }

            if (lockedInterview.Status != InterviewStatuses.Active)
            {
                await transaction.RollbackAsync(ct);
                return InvalidState<InterviewEnvelope>(NotActive);
            }

            var lockedTurn = await db.InterviewTurns
                .AsNoTracking()
                .FirstOrDefaultAsync(row => row.Id == turnId && row.InterviewId == interviewId, ct);
            if (lockedTurn is null
                || !string.IsNullOrWhiteSpace(lockedTurn.Answer)
                || await db.InterviewTurns.AnyAsync(
                    row => row.InterviewId == interviewId && row.Sequence > lockedTurn.Sequence, ct))
            {
                await transaction.RollbackAsync(ct);
                return InvalidState<InterviewEnvelope>(CurrentUnansweredOnly);
            }

            var hintCount = await db.InterviewTurnHints.CountAsync(hint => hint.TurnId == turnId, ct);
            if (hintCount >= HintPrompts.MaxHintsPerTurn)
            {
                await transaction.RollbackAsync(ct);
                return InvalidState<InterviewEnvelope>(CapReached);
            }

            if (hintCount + 1 != level)
            {
                await transaction.RollbackAsync(ct);
                return InvalidState<InterviewEnvelope>(AnotherHintAdded);
            }

            db.InterviewTurnHints.Add(new InterviewTurnHint
            {
                Id = Guid.NewGuid(),
                UserId = db.RequireUserId(),
                InterviewId = interviewId,
                TurnId = turnId,
                HintId = hintId,
                Level = level,
                Text = normalized,
                PromptVersion = HintPrompts.PromptVersion,
                ModelId = modelId,
                CreatedAt = now,
            });

            try
            {
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            }
            catch (DbUpdateException exception) when (IsUniqueViolation(exception))
            {
                await transaction.RollbackAsync(ct);
                db.ChangeTracker.Clear();
                var existing = await db.InterviewTurnHints
                    .AsNoTracking()
                    .AnyAsync(hint => hint.TurnId == turnId && hint.HintId == hintId, ct);
                var reloaded = await db.Interviews
                    .FirstOrDefaultAsync(row => row.Id == interviewId, ct);
                if (reloaded is null)
                {
                    return Failed<InterviewEnvelope>(InterviewErrors.NotFound);
                }

                return existing
                    ? Ok(await EnvelopeAsync(reloaded, ct))
                    : InvalidState<InterviewEnvelope>(AnotherHintAdded);
            }
        }

        db.ChangeTracker.Clear();
        var current = await db.Interviews.FirstOrDefaultAsync(row => row.Id == interviewId, ct);
        if (current is null)
        {
            return Failed<InterviewEnvelope>(InterviewErrors.NotFound);
        }

        if (await budget.IsOverReservedAsync(current, ct))
        {
            await InterviewPause.PauseForBudgetAsync(db, budget, clock, current, ct);
        }

        return Ok(await EnvelopeAsync(current, ct));
    }

    private async Task<InterviewEnvelope> EnvelopeAsync(Interview interview, CancellationToken ct)
    {
        var latestTurn = await db.InterviewTurns
            .AsNoTracking()
            .Where(turn => turn.InterviewId == interview.Id)
            .OrderByDescending(turn => turn.Sequence)
            .FirstOrDefaultAsync(ct);

        return await InterviewDetailReader.EnvelopeAsync(
            db,
            interview,
            latestTurn,
            await budget.ReservationPhpAsync(interview.Id, ct),
            ct);
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    private static DocumentOutcome<T> Ok<T>(T value) => new DocumentOutcome<T>.Ok(value);

    private static DocumentOutcome<T> Failed<T>((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(error.Status, error.Code, error.Detail);

    private static DocumentOutcome<T> Invalid<T>(string key, string message) =>
        new DocumentOutcome<T>.Invalid(new Dictionary<string, string[]> { [key] = [message] });

    private static DocumentOutcome<T> InvalidState<T>(string detail) =>
        Failed<T>(InterviewErrors.InvalidState(detail));
}
