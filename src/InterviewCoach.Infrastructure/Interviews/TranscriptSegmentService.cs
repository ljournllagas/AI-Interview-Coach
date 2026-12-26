using InterviewCoach.Application.Auth;
using InterviewCoach.Application.Diagnostics;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Interviews;

public sealed class TranscriptSegmentService(
    AppDbContext db,
    InterviewSweep sweep,
    InterviewBudget budget,
    AnswerEvaluationService evaluations,
    LiveUsageRecorder liveUsage,
    IVoiceEventLog voiceLog,
    ICurrentUser currentUser,
    TimeProvider clock)
{
    private const int MaxQuestionLength = 4000;

    private const int MaxAnswerLength = 20_000;

    private static readonly InterviewPlanner Planner = new();

    public async Task<DocumentOutcome<TranscriptSegmentResponse>> AppendAsync(
        Guid interviewId,
        TranscriptSegmentBatch batch,
        CancellationToken ct)
    {
        var startedAt = clock.GetUtcNow();
        void Reject(string reason, string? status = null) => voiceLog.Write(
            "api",
            "warning",
            "voice.api.segment_batch.rejected",
            new { interviewId, reason, status },
            timestamp: clock.GetUtcNow());

        var validation = Validate(batch);
        if (validation is not null)
        {
            Reject("invalid_batch");
            return validation;
        }

        await sweep.RunAsync(ct);
        var interview = await db.Interviews.FirstOrDefaultAsync(row => row.Id == interviewId, ct);
        if (interview is null)
        {
            Reject("not_found");
            return Failed(InterviewErrors.NotFound);
        }

        if (interview.Channel != InterviewChannels.Voice)
        {
            Reject("not_voice", interview.Status);
            return Failed(InterviewErrors.InvalidState("This interview isn't a voice interview."));
        }

        if (interview.Status != InterviewStatuses.Active)
        {
            Reject("not_active", interview.Status);
            return Failed(InterviewErrors.InvalidState("This interview isn't active."));
        }

        var parsed = batch.Segments!
            .Select(segment => (Input: segment, Id: Guid.Parse(segment.SegmentId!)))
            .ToList();

        var plan = Planner.Parse(interview.Plan);
        var now = clock.GetUtcNow();
        var attachedAnswers = new List<InterviewTurn>();

        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            // The row lock serializes appends and holds any lifecycle transition until rechecked below.
            await LockAsync(interview, ct);
            if (interview.Channel != InterviewChannels.Voice)
            {
                await transaction.RollbackAsync(ct);
                Reject("not_voice", interview.Status);
                return Failed(InterviewErrors.InvalidState("This interview isn't a voice interview."));
            }

            if (interview.Status != InterviewStatuses.Active)
            {
                await transaction.RollbackAsync(ct);
                Reject("not_active", interview.Status);
                return Failed(InterviewErrors.InvalidState("This interview isn't active."));
            }

            var existingById = await db.TranscriptSegments
                .Where(row => row.InterviewId == interviewId && parsed.Select(p => p.Id).Contains(row.SegmentId))
                .ToDictionaryAsync(row => row.SegmentId, ct);

            foreach (var (input, id) in parsed)
            {
                if (existingById.TryGetValue(id, out var existing)
                    && (existing.TurnIndex != input.TurnIndex
                        || existing.Direction != input.Direction
                        || existing.Sequence != input.Sequence))
                {
                    await transaction.RollbackAsync(ct);
                    Reject("segment_conflict");
                    return Invalid("Keep a segment's turn, direction and order.");
                }
            }

            var rowsById = new Dictionary<Guid, TranscriptSegment>(existingById);
            foreach (var (input, segmentId) in parsed)
            {
                var text = input.Text!.Trim();
                if (rowsById.TryGetValue(segmentId, out var existing))
                {
                    if (existing.IsFinal)
                    {
                        continue;
                    }

                    existing.Text = text;
                    existing.IsFinal = input.Final;
                    existing.UpdatedAt = now;
                }
                else
                {
                    var row = new TranscriptSegment
                    {
                        Id = Guid.NewGuid(),
                        InterviewId = interviewId,
                        SegmentId = segmentId,
                        TurnIndex = input.TurnIndex,
                        Direction = input.Direction!,
                        Sequence = input.Sequence,
                        Text = text,
                        IsFinal = input.Final,
                        CreatedAt = now,
                        UpdatedAt = now,
                    };
                    db.TranscriptSegments.Add(row);
                    rowsById[segmentId] = row;
                }
            }

            await db.SaveChangesAsync(ct);

            await MaterializeTurnsAsync(interview, plan, now, attachedAnswers, ct);
            await AttachAnswersAsync(interview, now, attachedAnswers, ct);

            var turns = await LoadTurnsAsync(interview.Id, ct);
            interview.VoiceSummary = VoiceSummary.Build(interview, turns);
            interview.LastCheckpointAt = now;
            interview.UpdatedAt = now;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        var backgroundUserId = currentUser.RequireUserId();
        foreach (var turn in attachedAnswers.OrderBy(turn => turn.Sequence))
        {
            // Evaluation calls the reasoning model and must never hold up the Live turn response.
            _ = EvaluateInBackgroundAsync(interview.Id, turn.Id, backgroundUserId);
        }

        if (batch.Usage is not null)
        {
            await liveUsage.RecordAsync(interview, batch.Usage, ct);
        }

        string? voiceContext = null;
        var paused = false;
        if (await budget.IsOverReservedAsync(interview, ct))
        {
            await InterviewPause.PauseForBudgetAsync(db, budget, clock, interview, ct);
            paused = true;
            voiceLog.Write(
                "api",
                "warning",
                "voice.api.usage.overrun",
                new { interviewId, reason = "budget", paused = true },
                timestamp: clock.GetUtcNow());
        }

        if (!paused && interview.Status == InterviewStatuses.Active && attachedAnswers.Count > 0)
        {
            voiceContext = await BuildSteeringContextAsync(interview, plan, attachedAnswers, ct);
        }

        var firstSegmentId = parsed.Count > 0 ? parsed[0].Id : (Guid?)null;
        var usageId = Guid.TryParse(batch.Usage?.UsageId, out var parsedUsageId)
            ? parsedUsageId
            : (Guid?)null;
        voiceLog.Write(
            "api",
            "info",
            "voice.api.segment_batch.accepted",
            new
            {
                interviewId,
                segmentId = firstSegmentId,
                turnIndex = batch.Segments?.FirstOrDefault()?.TurnIndex,
                usageId,
                segmentCount = parsed.Count,
                finalCount = batch.Segments?.Count(segment => segment.Final) ?? 0,
                attachedAnswers = attachedAnswers.Count,
                paused,
                steeringQueued = voiceContext is not null,
                latencyMs = (int)(clock.GetUtcNow() - startedAt).TotalMilliseconds,
            },
            timestamp: clock.GetUtcNow());

        return new DocumentOutcome<TranscriptSegmentResponse>.Ok(
            new TranscriptSegmentResponse(await EnvelopeAsync(interview, ct), voiceContext));
    }

    private async Task EvaluateInBackgroundAsync(Guid interviewId, Guid turnId, Guid userId)
    {
        try
        {
            using var impersonated = UserContext.Impersonate(userId);
            await evaluations.EvaluateAsync(interviewId, turnId, CancellationToken.None);
        }
        catch (Exception)
        {
            // A failed evaluation never fails the batch; the evaluation service logs AI failures.
        }
    }

    private async Task LockAsync(Interview interview, CancellationToken ct)
    {
        await db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM interviews WHERE id = {interview.Id} AND user_id = {db.RequireUserId()} FOR UPDATE", ct);
        await db.Entry(interview).ReloadAsync(ct);
    }

    private async Task MaterializeTurnsAsync(
        Interview interview,
        InterviewPlan plan,
        DateTimeOffset now,
        List<InterviewTurn> attachedAnswers,
        CancellationToken ct)
    {
        while (true)
        {
            var turns = await LoadTurnsAsync(interview.Id, ct);
            var nextIndex = turns.Count == 0 ? 1 : turns.Max(turn => turn.Sequence) + 1;
            var outputs = await FinalSegmentsAsync(interview.Id, nextIndex, TranscriptDirections.Output, ct);
            if (outputs.Count == 0)
            {
                return;
            }

            var question = Truncate(JoinSegments(outputs), MaxQuestionLength);
            if (VoicePrompts.IsCompletionMessage(question))
            {
                return;
            }

            var behavioralKey = VoicePrompts.FixedQuestionKey(plan, question);
            var competency = behavioralKey ?? interview.VoiceNextCompetency;
            if (string.IsNullOrWhiteSpace(competency))
            {
                competency = await PinnedCompetencyAsync(interview, plan, nextIndex, turns, ct);
            }

            interview.VoiceNextCompetency = null;
            var turn = new InterviewTurn
            {
                Id = Guid.NewGuid(),
                InterviewId = interview.Id,
                Sequence = nextIndex,
                Question = question,
                CompetencyKey = competency,
                IsFollowUp = false,
                QuestionType = behavioralKey is null ? "live_voice" : BehavioralThemes.QuestionType,
                CreatedAt = now,
            };
            db.InterviewTurns.Add(turn);
            await db.SaveChangesAsync(ct);
            voiceLog.Write(
                "api",
                "info",
                "voice.api.turn.materialized",
                new
                {
                    interviewId = interview.Id,
                    turnIndex = nextIndex,
                    sequence = turn.Sequence,
                    turnId = turn.Id,
                    questionLength = turn.Question.Length,
                    competencyKey = competency,
                },
                timestamp: now);

            var inputs = await FinalSegmentsAsync(interview.Id, nextIndex, TranscriptDirections.Input, ct);
            if (inputs.Count > 0 && AttachAnswer(turn, inputs, now))
            {
                attachedAnswers.Add(turn);
                await db.SaveChangesAsync(ct);
            }
        }
    }

    private async Task AttachAnswersAsync(
        Interview interview,
        DateTimeOffset now,
        List<InterviewTurn> attachedAnswers,
        CancellationToken ct)
    {
        var unanswered = await db.InterviewTurns
            .Where(turn => turn.InterviewId == interview.Id && turn.Answer == null)
            .OrderBy(turn => turn.Sequence)
            .ToListAsync(ct);

        foreach (var turn in unanswered)
        {
            var inputs = await FinalSegmentsAsync(interview.Id, turn.Sequence, TranscriptDirections.Input, ct);
            if (inputs.Count > 0 && AttachAnswer(turn, inputs, now) && !attachedAnswers.Contains(turn))
            {
                attachedAnswers.Add(turn);
            }
        }

        if (attachedAnswers.Count > 0)
        {
            await db.SaveChangesAsync(ct);
        }
    }

    private static string JoinSegments(IEnumerable<TranscriptSegment> segments)
    {
        var builder = new System.Text.StringBuilder();
        foreach (var segment in segments)
        {
            var text = segment.Text;
            if (text.Length == 0)
            {
                continue;
            }

            if (builder.Length > 0 && !char.IsWhiteSpace(builder[^1]) && !char.IsWhiteSpace(text[0]))
            {
                builder.Append(' ');
            }

            builder.Append(text);
        }

        return builder.ToString();
    }

    private static bool AttachAnswer(InterviewTurn turn, List<TranscriptSegment> inputs, DateTimeOffset now)
    {
        turn.Answer = Truncate(JoinSegments(inputs), MaxAnswerLength);
        turn.AnsweredAt = now;
        turn.AnswerId = inputs[0].SegmentId;
        return true;
    }

    private async Task<string> PinnedCompetencyAsync(
        Interview interview,
        InterviewPlan plan,
        int turnIndex,
        List<InterviewTurn> priorTurns,
        CancellationToken ct)
    {
        if (turnIndex == 1)
        {
            return plan.Competencies.OrderByDescending(competency => competency.Weight).First().Key;
        }

        var directive = await evaluations.LatestDirectiveAsync(interview.Id, turnIndex - 2, ct);
        return Planner.NextCompetency(
            plan,
            priorTurns.Select(turn => new PlanTurnEvidence(turn.CompetencyKey, turn.IsFollowUp)).ToList(),
            directive);
    }

    private async Task<string?> BuildSteeringContextAsync(
        Interview interview,
        InterviewPlan plan,
        List<InterviewTurn> attachedAnswers,
        CancellationToken ct)
    {
        var lastAnswered = attachedAnswers.MaxBy(turn => turn.Sequence)!;
        var lagged = await evaluations.LatestDirectiveAsync(interview.Id, lastAnswered.Sequence - 1, ct);
        var turns = await LoadTurnsAsync(interview.Id, ct);
        var nextKey = Planner.NextCompetency(
            plan,
            turns.Select(turn => new PlanTurnEvidence(turn.CompetencyKey, turn.IsFollowUp)).ToList(),
            lagged);

        interview.VoiceNextCompetency = nextKey;
        interview.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);

        var remainingMinutes = Math.Max(
            0,
            (int)Math.Ceiling((interview.DurationLimitMinutes * 60 - interview.ActiveSeconds) / 60m));
        var note = VoicePrompts.SteeringNote(new VoicePromptInput(
            interview,
            plan,
            remainingMinutes,
            nextKey,
            lagged,
            null,
            FreshSession: false,
            turns.Select(turn => new VoicePriorTurn(turn.CompetencyKey, turn.Question, turn.Answer is not null)).ToList()));
        if (note.Length == 0)
        {
            return null;
        }

        voiceLog.Write(
            "api",
            "info",
            "voice.api.steering.queued",
            new
            {
                interviewId = interview.Id,
                turnIndex = lastAnswered.Sequence + 1,
                competencyKey = nextKey,
                steeringLength = note.Length,
            },
            timestamp: clock.GetUtcNow());
        return note;
    }

    private async Task<List<TranscriptSegment>> FinalSegmentsAsync(
        Guid interviewId, int turnIndex, string direction, CancellationToken ct) =>
        await db.TranscriptSegments
            .AsNoTracking()
            .Where(segment => segment.InterviewId == interviewId
                && segment.TurnIndex == turnIndex
                && segment.Direction == direction
                && segment.IsFinal)
            .OrderBy(segment => segment.Sequence)
            .ThenBy(segment => segment.CreatedAt)
            .ToListAsync(ct);

    private async Task<List<InterviewTurn>> LoadTurnsAsync(Guid interviewId, CancellationToken ct) =>
        await db.InterviewTurns
            .AsNoTracking()
            .Where(turn => turn.InterviewId == interviewId)
            .OrderBy(turn => turn.Sequence)
            .ToListAsync(ct);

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

    private static DocumentOutcome<TranscriptSegmentResponse>? Validate(TranscriptSegmentBatch batch)
    {
        var messages = new List<string>();
        if (batch.Segments is null || batch.Segments.Count is 0 or > 50)
        {
            return Invalid("Send between 1 and 50 transcript segments.");
        }

        foreach (var segment in batch.Segments)
        {
            if (!Guid.TryParse(segment.SegmentId, out _))
            {
                messages.Add("Provide a segment id.");
            }

            if (segment.TurnIndex is < 1 or > 1000)
            {
                messages.Add("Use a turn number between 1 and 1,000.");
            }

            if (segment.Sequence is < 1 or > 1000)
            {
                messages.Add("Use a segment order between 1 and 1,000.");
            }

            if (segment.Direction is not (TranscriptDirections.Input or TranscriptDirections.Output))
            {
                messages.Add("Choose input or output.");
            }

            var text = segment.Text?.Trim();
            if (string.IsNullOrEmpty(text) || text.Length > 4000)
            {
                messages.Add("Use between 1 and 4,000 characters.");
            }
        }

        var inconsistentIds = batch.Segments
            .Where(segment => Guid.TryParse(segment.SegmentId, out _))
            .GroupBy(segment => Guid.Parse(segment.SegmentId!))
            .Where(group => group
                .Select(segment => (segment.TurnIndex, segment.Direction, segment.Sequence))
                .Distinct()
                .Count() > 1)
            .Any();
        if (inconsistentIds)
        {
            messages.Add("Keep a segment's turn, direction and order.");
        }

        return messages.Count == 0 ? null : Invalid(messages.Distinct().ToArray());
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private static DocumentOutcome<TranscriptSegmentResponse> Failed(
        (int Status, string Code, string Detail) error) =>
        new DocumentOutcome<TranscriptSegmentResponse>.Failed(error.Status, error.Code, error.Detail);

    private static DocumentOutcome<TranscriptSegmentResponse> Invalid(params string[] messages) =>
        new DocumentOutcome<TranscriptSegmentResponse>.Invalid(
            new Dictionary<string, string[]> { ["segments"] = messages });
}
