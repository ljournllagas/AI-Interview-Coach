using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.DesignProblems;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InterviewCoach.Infrastructure.Interviews;

// Answer persistence, the parallel evaluation and next question, and the hard-limit/budget outcomes (R3/R7).
public sealed class InterviewTurnService(
    AppDbContext db,
    IGenerativeAIProvider ai,
    InterviewBudget budget,
    InterviewSweep sweep,
    AnswerEvaluationService evaluations,
    ReportService reports,
    TimeProvider clock)
{
    private const int MaxAnswerLength = 20_000;

    private const string DesignQuestionType = "scenarioDesign";

    private static readonly InterviewPlanner Planner = new();

    public async Task<OpeningTurnDraft> GenerateOpeningAsync(Interview interview, CancellationToken ct)
    {
        var plan = Planner.Parse(interview.Plan);
        if (interview.Format == InterviewFormats.DesignRound)
        {
            // Fixed text, no AI call. The lead competency is first in a design plan.
            var problem = DesignProblemCatalog.Find(plan.DesignProblemId)!;
            return new OpeningTurnDraft(
                $"{problem.Title}\n\n{problem.Goal}\n\n{problem.Context}\n\nWhat do you want to know before you start?",
                plan.Competencies[0].Key,
                false,
                DesignQuestionType,
                DesignStages.Requirements);
        }

        if (plan.BehavioralThemes.Count > 0)
        {
            return new OpeningTurnDraft(
                BehavioralThemes.OpeningQuestion,
                BehavioralThemes.IntroductionKey,
                false,
                BehavioralThemes.QuestionType);
        }

        var competency = plan.Competencies
            .OrderByDescending(item => item.Weight)
            .First();
        var prompt = await BuildPromptAsync(
            interview,
            plan,
            competency.Key,
            [],
            newAnswer: null,
            plan.ActiveMinutes,
            plan.Difficulty,
            previousDirective: null,
            opening: true,
            ct);
        var decision = await GenerateAsync(
            interview, plan, competency.Key, answeredCompetency: null, followUpsUsed: 0, sequence: 1, opening: true, prompt, ct);

        return new OpeningTurnDraft(
            decision.Question, decision.CompetencyKey, decision.IsFollowUp, decision.QuestionType);
    }

    public async Task<DocumentOutcome<InterviewEnvelope>> AnswerAsync(
        Guid interviewId,
        AnswerInput input,
        CancellationToken ct)
    {
        if (!Guid.TryParse(input.AnswerId, out var answerId))
        {
            return Invalid<InterviewEnvelope>("answerId", "Provide an answer id.");
        }

        await sweep.RunAsync(ct);
        var interview = await db.Interviews.FirstOrDefaultAsync(row => row.Id == interviewId, ct);
        if (interview is null)
        {
            return Failed<InterviewEnvelope>(InterviewErrors.NotFound);
        }

        var replay = await db.InterviewTurns
            .AsNoTracking()
            .SingleOrDefaultAsync(turn => turn.InterviewId == interviewId && turn.AnswerId == answerId, ct);
        if (replay is not null)
        {
            return await ReplayAsync(interview, replay, ct);
        }

        if (interview.Status != InterviewStatuses.Active)
        {
            return InvalidState<InterviewEnvelope>("This interview isn't active.");
        }

        var text = input.Text?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > MaxAnswerLength)
        {
            return Invalid<InterviewEnvelope>("text", "Write between 1 and 20,000 characters.");
        }

        if (text.Contains('\0'))
        {
            return Invalid<InterviewEnvelope>("text", "Remove the null characters from your answer.");
        }

        if (input.Board is not null
            && (interview.Format != InterviewFormats.DesignRound || interview.Channel != InterviewChannels.Text))
        {
            return Invalid<InterviewEnvelope>("board", "A board needs a design round in text.");
        }

        var board = DesignBoardRules.Normalize(input.Board);
        if (board.Error is not null)
        {
            return Invalid<InterviewEnvelope>("board", board.Error);
        }

        var boardJson = DesignBoardRules.Write(board.Board);

        var newest = await db.InterviewTurns
            .Where(turn => turn.InterviewId == interviewId)
            .OrderByDescending(turn => turn.Sequence)
            .FirstOrDefaultAsync(ct);
        if (newest is null || newest.Answer is not null)
        {
            return InvalidState<InterviewEnvelope>("There is no question to answer.");
        }

        var now = clock.GetUtcNow();
        AddGap(interview, now);
        interview.LastSeenAt = now;
        interview.LastCheckpointAt = now;
        interview.UpdatedAt = now;
        var hardLimit = interview.ActiveSeconds >= interview.DurationLimitMinutes * 60;

        // The answer is committed while the Interview is still active; ended and the report come after the evaluation (R3).
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            var affected = await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE interview_turns
                SET answer = {text}, answer_id = {answerId}, answered_at = {now}, answer_board = {boardJson}::jsonb
                WHERE id = {newest.Id} AND user_id = {db.RequireUserId()}
                    AND answer IS NULL
                    AND NOT EXISTS (
                        SELECT 1 FROM interview_turns later
                        WHERE later.interview_id = {interviewId} AND later.sequence > {newest.Sequence})
                    AND EXISTS (
                        SELECT 1 FROM interviews active
                        WHERE active.id = {interviewId} AND active.status = 'active')
                """,
                ct);
            if (affected == 0)
            {
                await transaction.RollbackAsync(ct);
                await db.Entry(interview).ReloadAsync(ct);
                return InvalidState<InterviewEnvelope>(
                    interview.Status == InterviewStatuses.Active
                        ? "There is no question to answer."
                        : "This interview isn't active.");
            }

            // The stamp is conditional, so a transition that commits after the answer never regresses.
            var stamped = await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE interviews
                SET last_seen_at = {now}, last_checkpoint_at = {now}, updated_at = {now},
                    active_seconds = {interview.ActiveSeconds}
                WHERE id = {interviewId} AND user_id = {db.RequireUserId()} AND status = 'active'
                """,
                ct);
            if (stamped == 0)
            {
                await transaction.RollbackAsync(ct);
                await db.Entry(interview).ReloadAsync(ct);
                return InvalidState<InterviewEnvelope>("This interview isn't active.");
            }

            await transaction.CommitAsync(ct);
        }

        newest.Answer = text;
        newest.AnsweredAt = now;
        newest.AnswerId = answerId;
        newest.AnswerBoard = boardJson;

        // The evaluation runs in a child scope in parallel with next-question generation (R3/R9).
        var evaluation = evaluations.EvaluateAsync(interview.Id, newest.Id, ct);

        if (hardLimit || await IsClosedAsync(interview, ct))
        {
            // The evaluation row commits before the ended claim, so the report includes the final Turn (R3).
            // A failed evaluation must never stop the hard-limit end.
            try
            {
                await evaluation;
            }
            catch (Exception)
            {
                // The evaluation is optional; the end is not.
            }

            await EndAsync(interview, now, CancellationToken.None);
            return Ok(await EnvelopeAsync(interview, ct));
        }

        var outcome = await GenerateNextAsync(interview, newest, text, ct);
        try
        {
            await evaluation;
        }
        catch (Exception)
        {
            // A failed evaluation never fails the answer (R3).
        }

        return outcome;
    }

    public async Task<DocumentOutcome<TranscriptView>> TranscriptAsync(Guid interviewId, CancellationToken ct)
    {
        await sweep.RunAsync(ct);
        var interview = await db.Interviews
            .AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == interviewId, ct);
        if (interview is null)
        {
            return Failed<TranscriptView>(InterviewErrors.NotFound);
        }

        var turns = await db.InterviewTurns
            .AsNoTracking()
            .Where(turn => turn.InterviewId == interviewId)
            .OrderBy(turn => turn.Sequence)
            .ToListAsync(ct);
        var hintsByTurn = await InterviewDetailReader.HintsForInterviewAsync(db, interviewId, ct);

        return Ok(new TranscriptView(
            await InterviewDetailReader.DetailAsync(
                db,
                interview,
                await budget.ReservationPhpAsync(interviewId, ct),
                ct),
            turns.Select(turn => InterviewViews.Turn(
                turn,
                hintsByTurn.TryGetValue(turn.Id, out var hints) ? hints : [])).ToList()));
    }

    private async Task<DocumentOutcome<InterviewEnvelope>> ReplayAsync(
        Interview interview,
        InterviewTurn replay,
        CancellationToken ct)
    {
        if (interview.Status == InterviewStatuses.Active
            && interview.Channel == InterviewChannels.Text
            && await IsClosedAsync(interview, ct))
        {
            await EndAsync(interview, clock.GetUtcNow(), CancellationToken.None);
            return Ok(await EnvelopeAsync(interview, ct));
        }

        var hasLater = await db.InterviewTurns
            .AnyAsync(turn => turn.InterviewId == interview.Id && turn.Sequence > replay.Sequence, ct);
        if (interview.Status == InterviewStatuses.Active
            && !hasLater
            && await IsReservedAsync(interview, ct))
        {
            return await GenerateNextAsync(interview, replay, replay.Answer ?? string.Empty, ct);
        }

        return Ok(await EnvelopeAsync(interview, ct));
    }

    // The generation half of the next-question path: prompt, model call and validation, with no writes.
    public async Task<TurnDecision> GenerateNextDecisionAsync(
        Interview interview,
        InterviewTurn answered,
        string answerText,
        CancellationToken ct)
    {
        var plan = Planner.Parse(interview.Plan);
        var turns = await db.InterviewTurns
            .AsNoTracking()
            .Where(turn => turn.InterviewId == interview.Id)
            .OrderBy(turn => turn.Sequence)
            .ToListAsync(ct);

        var remainingMinutes = Math.Max(
            0,
            (int)Math.Ceiling((interview.DurationLimitMinutes * 60 - interview.ActiveSeconds) / 60m));
        if (interview.Format == InterviewFormats.DesignRound)
        {
            return await GenerateDesignAsync(
                interview,
                plan,
                turns.Where(turn => turn.Sequence <= answered.Sequence).ToList(),
                answerText,
                remainingMinutes,
                ct);
        }

        var evidence = turns.Select(turn => new PlanTurnEvidence(turn.CompetencyKey, turn.IsFollowUp)).ToList();
        if (InterviewPlanner.ClosingDue(plan, evidence, remainingMinutes))
        {
            return new TurnDecision(
                TurnDisposition.Accept,
                BehavioralThemes.ClosingQuestion,
                BehavioralThemes.ClosingKey,
                false,
                BehavioralThemes.QuestionType);
        }

        // One completed turn of lag: Turn N reads the newest directive with sequence <= N-2 (R3).
        var directive = await evaluations.LatestDirectiveAsync(interview.Id, answered.Sequence - 1, ct);
        var requiredTheme = InterviewPlanner.RequiredTheme(plan, evidence, remainingMinutes);
        var requested = requiredTheme ?? Planner.NextCompetency(plan, evidence, directive);
        var answeredCompetency = answered.CompetencyKey;
        var followUpsUsed = turns.Count(turn => turn.IsFollowUp && turn.CompetencyKey == answeredCompetency);
        var sequence = answered.Sequence + 1;
        var themeFollowUpAllowed = requiredTheme is null
            && !answered.IsFollowUp
            && followUpsUsed == 0
            && BehavioralThemes.Find(answeredCompetency) is not null;
        var noFollowUp = requiredTheme is not null
            || (BehavioralThemes.IsBehavioralKey(answeredCompetency) && !themeFollowUpAllowed);

        var prompt = await BuildPromptAsync(
            interview,
            plan,
            requested,
            turns,
            answerText,
            remainingMinutes,
            InterviewPlanner.EffectiveDifficulty(plan, directive),
            directive,
            opening: false,
            ct,
            themeFollowUpAllowed,
            noFollowUp);

        return await GenerateAsync(
            interview, plan, requested, answeredCompetency, followUpsUsed, sequence, opening: false, prompt, ct);
    }

    private async Task<DocumentOutcome<InterviewEnvelope>> GenerateNextAsync(
        Interview interview,
        InterviewTurn answered,
        string answerText,
        CancellationToken ct)
    {
        var sequence = answered.Sequence + 1;
        TurnDecision decision;
        try
        {
            decision = await GenerateNextDecisionAsync(interview, answered, answerText, ct);
        }
        catch (AiException error)
        {
            return new DocumentOutcome<InterviewEnvelope>.AiFailed(error);
        }

        var now = clock.GetUtcNow();
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            await LockAsync(interview, ct);
            if (interview.Status != InterviewStatuses.Active)
            {
                await transaction.RollbackAsync(ct);
                return Ok(await EnvelopeAsync(interview, ct));
            }

            var turn = new InterviewTurn
            {
                Id = Guid.NewGuid(),
                InterviewId = interview.Id,
                Sequence = sequence,
                Question = decision.Question,
                CompetencyKey = decision.CompetencyKey,
                IsFollowUp = decision.IsFollowUp,
                QuestionType = decision.QuestionType,
                DesignStage = decision.DesignStage,
                CreatedAt = now,
            };
            db.InterviewTurns.Add(turn);
            interview.UpdatedAt = now;

            try
            {
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            }
            catch (DbUpdateException exception) when (IsUniqueViolation(exception))
            {
                await transaction.RollbackAsync(ct);
                await db.Entry(interview).ReloadAsync(ct);
                return Ok(await EnvelopeAsync(interview, ct));
            }
        }

        if (await budget.IsOverReservedAsync(interview, ct))
        {
            await PauseForBudgetAsync(interview, ct);
        }

        return Ok(await EnvelopeAsync(interview, ct));
    }

    private async Task<TurnDecision> GenerateAsync(
        Interview interview,
        InterviewPlan plan,
        string requestedCompetency,
        string? answeredCompetency,
        int followUpsUsed,
        int sequence,
        bool opening,
        string prompt,
        CancellationToken ct)
    {
        var request = new StructuredRequest(
            $"interview:{interview.Id}:turn:{sequence}:gen:{Suffix()}",
            TaskAliases.TextReasoning,
            InterviewPrompts.SystemInstruction,
            prompt,
            InterviewPrompts.SchemaJson,
            interview.Id);

        var result = await ai.GenerateStructuredAsync<TurnModel>(request, ct);
        var decision = TurnValidation.Decide(
            result.Value, plan, requestedCompetency, answeredCompetency, followUpsUsed, opening, corrected: false);
        if (decision.Disposition == TurnDisposition.Correct)
        {
            var correction = request with
            {
                OperationId = $"interview:{interview.Id}:turn:{sequence}:fix:{Suffix()}",
                UserContent = request.UserContent
                    + "\n\nYour previous question was rejected. "
                    + (BehavioralThemes.Find(requestedCompetency) is not null
                        || (result.Value.IsFollowUp && BehavioralThemes.Find(answeredCompetency) is not null)
                        ? "Ask with question type behavioral and at most 2,000 characters."
                        : "Ask the requested competency with an allowed question type and at most 2,000 characters."),
            };
            result = await ai.GenerateStructuredAsync<TurnModel>(correction, ct);
            decision = TurnValidation.Decide(
                result.Value, plan, requestedCompetency, answeredCompetency, followUpsUsed, opening, corrected: true);
        }

        return decision.Disposition == TurnDisposition.Failed
            ? throw new AiOutputInvalidException()
            : decision;
    }

    // The server picks the stage, competency and follow-up flag; the model writes only the question.
    // turns ends with the answered Turn.
    private async Task<TurnDecision> GenerateDesignAsync(
        Interview interview,
        InterviewPlan plan,
        IReadOnlyList<InterviewTurn> turns,
        string answerText,
        int remainingMinutes,
        CancellationToken ct)
    {
        var answered = turns[^1];
        var sequence = answered.Sequence + 1;
        var turnStages = turns.Select(turn => turn.DesignStage!).ToList();
        var stage = DesignRoundRules.NextStage(
            interview.DurationLimitMinutes, plan.Stages!, turnStages, interview.ActiveSeconds);
        var request = new StructuredRequest(
            $"interview:{interview.Id}:turn:{sequence}:gen:{Suffix()}",
            TaskAliases.TextReasoning,
            InterviewPrompts.DesignSystemInstruction,
            InterviewPrompts.DesignUserContent(new DesignTurnPromptInput(
                DesignProblemCatalog.Find(plan.DesignProblemId)!,
                stage,
                turns.SkipLast(1).Select(turn => (turn.Question, turn.Answer)).ToList(),
                answered.Question,
                answerText,
                remainingMinutes,
                interview.TargetLevel,
                DesignBoardText.Of(answered.AnswerBoard))),
            InterviewPrompts.SchemaJson,
            interview.Id);

        var question = await AskAsync(request);
        if (question is null)
        {
            question = await AskAsync(request with
            {
                OperationId = $"interview:{interview.Id}:turn:{sequence}:fix:{Suffix()}",
                UserContent = request.UserContent
                    + "\n\nYour previous question was rejected. Ask one question of at most 2,000 characters.",
            }) ?? throw new AiOutputInvalidException();
        }

        return new TurnDecision(
            TurnDisposition.Accept,
            question,
            DesignRoundRules.CompetencyFor(plan, stage, turnStages),
            turnStages.Contains(stage),
            DesignQuestionType,
            stage);

        // Null when the question is empty or too long.
        async Task<string?> AskAsync(StructuredRequest ask)
        {
            var text = (await ai.GenerateStructuredAsync<TurnModel>(ask, ct)).Value.Question?.Trim();
            return text is { Length: > 0 and <= TurnValidation.MaxQuestionLength } ? text : null;
        }
    }

    private async Task<string> BuildPromptAsync(
        Interview interview,
        InterviewPlan plan,
        string requestedCompetency,
        IReadOnlyList<InterviewTurn> turns,
        string? newAnswer,
        int remainingMinutes,
        PlanDifficulty difficulty,
        EvaluationDirective? previousDirective,
        bool opening,
        CancellationToken ct,
        bool themeFollowUpAllowed = false,
        bool noFollowUp = false)
    {
        string? jobTitle = null;
        var analyses = new List<string>();
        if (interview.JobDescriptionVersionId is { } jobVersionId
            && await db.JobDescriptionVersions.AsNoTracking()
                .FirstOrDefaultAsync(version => version.Id == jobVersionId, ct) is { } jobVersion)
        {
            jobTitle = await db.JobDescriptions.AsNoTracking()
                .Where(job => job.Id == jobVersion.JobDescriptionId)
                .Select(job => job.Title)
                .FirstOrDefaultAsync(ct);
            if (jobVersion is { AnalysisStatus: AnalysisStatuses.Completed, Analysis: { } analysis })
            {
                analyses.Add(analysis);
            }
        }

        if (interview.ResumeVersionId is { } resumeVersionId
            && await db.ResumeVersions.AsNoTracking()
                .FirstOrDefaultAsync(version => version.Id == resumeVersionId, ct) is
                { AnalysisStatus: AnalysisStatuses.Completed, Analysis: { } resumeAnalysis })
        {
            analyses.Add(resumeAnalysis);
        }

        var staticReviewLanguage = await GetStaticReviewLanguageAsync(interview, ct);
        return InterviewPrompts.UserContent(new TurnPromptInput(
            plan,
            requestedCompetency,
            turns.Select(turn => new TurnPromptTurn(turn.Sequence, turn.Question, turn.Answer)).ToList(),
            newAnswer,
            remainingMinutes,
            interview.TargetRoleTitle,
            jobTitle,
            analyses,
            opening,
            difficulty,
            staticReviewLanguage,
            previousDirective,
            themeFollowUpAllowed,
            noFollowUp));
    }

    private async Task<string?> GetStaticReviewLanguageAsync(Interview interview, CancellationToken ct)
    {
        var capabilities = await db.CareerProfileVersions
            .AsNoTracking()
            .Where(version => version.Id == interview.CareerProfileVersionId)
            .Select(version => version.CodingCapabilities)
            .FirstOrDefaultAsync(ct);
        if (string.IsNullOrWhiteSpace(capabilities))
        {
            return null;
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<List<CodingCapability>>(
                capabilities,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            var capability = parsed?.FirstOrDefault(capability =>
                IsSupportedStaticReviewLanguage(capability.Language)
                && capability.EditorMode == "static-review"
                && capability.StaticReview
                && !capability.Execution);
            return capability?.Language.Trim().ToLowerInvariant();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool IsSupportedStaticReviewLanguage(string? language) =>
        string.Equals(language?.Trim(), "csharp", StringComparison.OrdinalIgnoreCase)
        || string.Equals(language?.Trim(), "python", StringComparison.OrdinalIgnoreCase);

    // Only the request whose conditional update flips 'active' to 'ended' generates the report and reconciles (R3/R5/R9).
    internal async Task EndAsync(Interview interview, DateTimeOffset now, CancellationToken ct)
    {
        var affected = await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE interviews
            SET status = 'ended', ended_at = {now}, updated_at = {now}
            WHERE id = {interview.Id} AND user_id = {db.RequireUserId()} AND status = 'active'
            """,
            ct);

        await db.Entry(interview).ReloadAsync(ct);
        if (affected > 0)
        {
            await reports.GenerateAsync(interview, ct);
        }
    }

    // Closed is read from every Turn, because a voice reply after the closing question becomes a new Turn.
    // A design round has no closing question: it closes after its last summary answer.
    private async Task<bool> IsClosedAsync(Interview interview, CancellationToken ct)
    {
        if (interview.Format == InterviewFormats.DesignRound)
        {
            var turns = await db.InterviewTurns
                .AsNoTracking()
                .Where(turn => turn.InterviewId == interview.Id)
                .OrderBy(turn => turn.Sequence)
                .Select(turn => new { turn.DesignStage, Answered = turn.Answer != null })
                .ToListAsync(ct);
            return DesignRoundRules.RoundComplete(
                turns.Select(turn => turn.DesignStage!).ToList(), turns[^1].Answered);
        }

        return await db.InterviewTurns.AnyAsync(
            turn => turn.InterviewId == interview.Id
                && turn.CompetencyKey == BehavioralThemes.ClosingKey
                && turn.Answer != null,
            ct);
    }

    // Holds the Interview row until the transaction ends, so a pause or complete that commits after the
    // model call cannot leave a new question on a closed interview (R3/R6).
    private async Task LockAsync(Interview interview, CancellationToken ct)
    {
        await db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM interviews WHERE id = {interview.Id} AND user_id = {db.RequireUserId()} FOR UPDATE", ct);
        await db.Entry(interview).ReloadAsync(ct);
    }

    private Task PauseForBudgetAsync(Interview interview, CancellationToken ct) =>
        InterviewPause.PauseForBudgetAsync(db, budget, clock, interview, ct);

    private Task<bool> IsReservedAsync(Interview interview, CancellationToken ct) =>
        interview.ReservationLedgerEntryId is { } entryId
            ? db.AiUsageLedger.AnyAsync(
                entry => entry.Id == entryId && entry.ReservationStatus == "reserved", ct)
            : Task.FromResult(false);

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

    private static void AddGap(Interview interview, DateTimeOffset now)
    {
        if (interview.LastSeenAt is not { } lastSeen)
        {
            return;
        }

        var gap = (int)Math.Clamp((now - lastSeen).TotalSeconds, 0, 60);
        interview.ActiveSeconds += gap;
    }

    private static string Suffix() => Guid.NewGuid().ToString("N")[..8];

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
