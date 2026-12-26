using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Diagnostics;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Application.Settings;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.Settings;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.DesignProblems;
using InterviewCoach.Infrastructure.Documents.Analysis;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InterviewCoach.Infrastructure.Interviews;

// Creation and lifecycle; the text loop lives in InterviewTurnService (Task 5).
public sealed class InterviewService(
    AppDbContext db,
    InterviewBudget budget,
    InterviewSweep sweep,
    InterviewProfileSnapshot profiles,
    DesignRoundService designRounds,
    InterviewTurnService turns,
    ReportService reports,
    SettingsService settings,
    GeminiOptions gemini,
    IVoiceEventLog voiceLog,
    TimeProvider clock)
{
    private static readonly TimeSpan ResumeWindow = InterviewViews.ResumeWindow;

    private static readonly string[] OpenStatuses =
        [InterviewStatuses.Ready, InterviewStatuses.Active, InterviewStatuses.Paused, InterviewStatuses.Interrupted];

    private static readonly string[] ClosedOrExpiredStatuses =
    [
        InterviewStatuses.Ready,
        InterviewStatuses.Active,
        InterviewStatuses.Paused,
        InterviewStatuses.Interrupted,
        InterviewStatuses.Expired,
    ];

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<DocumentOutcome<InterviewEnvelope>> CreateAsync(
        CreateInterviewInput input,
        CancellationToken ct)
    {
        ProfileSnapshot? snapshot = null;
        if (!string.IsNullOrWhiteSpace(input.CareerProfileKey))
        {
            snapshot = await profiles.LoadAsync(input.CareerProfileKey, ct);
            if (snapshot is null)
            {
                return Failed<InterviewEnvelope>(InterviewErrors.CareerProfileNotFound);
            }
        }

        var errors = Validate(input);
        if (errors.Count > 0)
        {
            return new DocumentOutcome<InterviewEnvelope>.Invalid(errors);
        }

        snapshot ??= await profiles.LoadAsync(input.CareerProfileKey!, ct);
        if (snapshot is null)
        {
            return Failed<InterviewEnvelope>(InterviewErrors.CareerProfileNotFound);
        }

        JobDescriptionVersion? jobVersion = null;
        JobDescription? job = null;
        if (input.JobDescriptionVersionId is { } jobVersionId)
        {
            jobVersion = await db.JobDescriptionVersions.FirstOrDefaultAsync(version => version.Id == jobVersionId, ct);
            if (jobVersion is null)
            {
                return Failed<InterviewEnvelope>(DocumentErrors.DocumentVersionNotFound);
            }

            job = await db.JobDescriptions
                .FirstOrDefaultAsync(item => item.Id == jobVersion.JobDescriptionId, ct);
        }

        ResumeVersion? resumeVersion = null;
        if (input.ResumeVersionId is { } resumeVersionId)
        {
            resumeVersion = await db.ResumeVersions.FirstOrDefaultAsync(version => version.Id == resumeVersionId, ct);
            if (resumeVersion is null)
            {
                return Failed<InterviewEnvelope>(DocumentErrors.DocumentVersionNotFound);
            }
        }

        if (await settings.GetStateAsync(ct) != AiConsentState.Current)
        {
            return Failed<InterviewEnvelope>(InterviewErrors.ConsentRequired);
        }

        await WriteSweepAsync(ct);
        if (await db.Interviews.AnyAsync(interview => OpenStatuses.Contains(interview.Status), ct))
        {
            return Failed<InterviewEnvelope>(InterviewErrors.AlreadyActive);
        }

        var designRound = input.Format == InterviewFormats.DesignRound;
        var duration = input.DurationLimitMinutes
            ?? (designRound ? 45 : (int?)null)
            ?? await db.AppSettings.Select(settings => settings.DefaultDurationMinutes).FirstAsync(ct);
        var reservationPhp = budget.ReservationCost(duration, input.Channel!);
        if (!await budget.FitsAsync(reservationPhp, ct))
        {
            return Failed<InterviewEnvelope>(InterviewErrors.BudgetLimitReached);
        }

        var analysis = ReadCompletedAnalysis(jobVersion);
        var signals = analysis is null
            ? null
            : new JobDescriptionSignals(
                analysis.Title,
                SkillKeys(analysis.RequiredSkills),
                SkillKeys(analysis.NiceToHaveSkills));
        var title = ResolveRoleTitle(input.TargetRoleTitle?.Trim(), job, analysis, snapshot.Profile.DisplayName);
        var priorTurns = await profiles.PriorTurnsAsync(snapshot.Profile.ProfileKey, ct);
        DesignProblem? problem = null;
        if (designRound)
        {
            problem = await designRounds.ChooseAsync(snapshot, input.TargetLevel!, signals, ct);
            if (problem is null)
            {
                return new DocumentOutcome<InterviewEnvelope>.Invalid(new Dictionary<string, string[]>
                {
                    ["format"] = ["There is no design problem for this Career Profile and level yet."],
                });
            }
        }

        var plan = profiles.BuildPlan(
            snapshot,
            input.TargetLevel!,
            signals,
            priorTurns,
            duration,
            gemini.ReasoningModelId,
            input.Channel!,
            input.TargetCompetencyKey,
            problem);

        var now = clock.GetUtcNow();
        var interview = new Interview
        {
            Id = Guid.NewGuid(),
            Status = InterviewStatuses.Ready,
            CareerProfileKey = snapshot.Profile.ProfileKey,
            CareerProfileId = snapshot.Profile.Id,
            CareerProfileVersionId = snapshot.Version.Id,
            ProfileVersionNumber = snapshot.Version.VersionNumber,
            RubricVersion = snapshot.Version.RubricVersion,
            JobDescriptionVersionId = jobVersion?.Id,
            ResumeVersionId = resumeVersion?.Id,
            Mode = input.Mode!,
            Format = input.Format ?? InterviewFormats.Standard,
            Channel = input.Channel!,
            TargetLevel = input.TargetLevel!,
            StartingLevel = plan.StartingLevel,
            TargetRoleTitle = title,
            DurationLimitMinutes = duration,
            Plan = profiles.Serialize(plan),
            VoicePromptVersion = input.Channel == InterviewChannels.Voice ? VoicePrompts.PromptVersion : null,
            LiveModelId = input.Channel == InterviewChannels.Voice ? gemini.LiveModelId : null,
            LastCheckpointAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.Interviews.Add(interview);
        if (jobVersion is not null)
        {
            jobVersion.UsedAt = now;
            jobVersion.UpdatedAt = now;
        }

        if (resumeVersion is not null)
        {
            resumeVersion.UsedAt = now;
            resumeVersion.UpdatedAt = now;
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (IsOneOpenViolation(exception))
        {
            await transaction.RollbackAsync(ct);
            return Failed<InterviewEnvelope>(InterviewErrors.AlreadyActive);
        }

        await budget.ReserveAsync(interview, duration, ct);
        await transaction.CommitAsync(ct);

        return new DocumentOutcome<InterviewEnvelope>.Ok(
            new InterviewEnvelope(
                await InterviewDetailReader.DetailAsync(db, interview, reservationPhp, ct),
                null,
                false));
    }

    public async Task<DocumentOutcome<InterviewEnvelope>> StartAsync(Guid id, CancellationToken ct)
    {
        await WriteSweepAsync(ct);
        var interview = await FindAsync(id, ct);
        if (interview is null)
        {
            return NotFound<InterviewEnvelope>();
        }

        if (interview.Status == InterviewStatuses.Active)
        {
            return Ok(await EnvelopeAsync(interview, ct));
        }

        if (interview.Status != InterviewStatuses.Ready)
        {
            return InvalidState<InterviewEnvelope>("Only a ready interview can start.");
        }

        if (interview.Channel == InterviewChannels.Voice)
        {
            if (await settings.GetVoiceStateAsync(ct) != AiConsentState.Current)
            {
                return Failed<InterviewEnvelope>(InterviewErrors.VoiceConsentRequired);
            }

            var voiceNow = clock.GetUtcNow();
            await using var voiceTransaction = await db.Database.BeginTransactionAsync(ct);
            var voiceAffected = await ClaimActiveAsync(id, voiceNow, ct);
            await db.Entry(interview).ReloadAsync(ct);
            if (voiceAffected == 0)
            {
                await voiceTransaction.RollbackAsync(ct);
                return interview.Status == InterviewStatuses.Active
                    ? Ok(await EnvelopeAsync(interview, ct))
                    : InvalidState<InterviewEnvelope>("Only a ready interview can start.");
            }

            await voiceTransaction.CommitAsync(ct);
            return Ok(await EnvelopeAsync(interview, ct));
        }

        OpeningTurnDraft opening;
        try
        {
            opening = await turns.GenerateOpeningAsync(interview, ct);
        }
        catch (AiException error)
        {
            return new DocumentOutcome<InterviewEnvelope>.AiFailed(error);
        }

        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // The conditional update is the single-winner claim over the model call, so an abandon that won
        // in that window is never re-opened and no Turn lands on a closed interview.
        var affected = await ClaimActiveAsync(id, now, ct);
        await db.Entry(interview).ReloadAsync(ct);
        if (affected == 0)
        {
            await transaction.RollbackAsync(ct);
            return interview.Status == InterviewStatuses.Active
                ? Ok(await EnvelopeAsync(interview, ct))
                : InvalidState<InterviewEnvelope>("Only a ready interview can start.");
        }

        db.InterviewTurns.Add(new InterviewTurn
        {
            Id = Guid.NewGuid(),
            InterviewId = interview.Id,
            Sequence = 1,
            Question = opening.Question,
            CompetencyKey = opening.CompetencyKey,
            IsFollowUp = opening.IsFollowUp,
            QuestionType = opening.QuestionType,
            DesignStage = opening.DesignStage,
            CreatedAt = now,
        });

        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException exception) when (IsOpeningTurnConflict(exception))
        {
            // A concurrent start won the opening Turn; return its detail.
            await transaction.RollbackAsync(ct);
            await db.Entry(interview).ReloadAsync(ct);
            return Ok(await EnvelopeAsync(interview, ct));
        }

        if (await budget.IsOverReservedAsync(interview, ct))
        {
            await PauseForBudgetAsync(interview, ct);
        }

        return Ok(await EnvelopeAsync(interview, ct));
    }

    public async Task<DocumentOutcome<InterviewEnvelope>> ContinueInTextAsync(Guid id, CancellationToken ct)
    {
        await WriteSweepAsync(ct);
        var interview = await FindAsync(id, ct);
        if (interview is null)
        {
            return NotFound<InterviewEnvelope>();
        }

        var wasVoice = interview.Channel == InterviewChannels.Voice;
        void ContinueFailed(string reason) => voiceLog.Write(
            "api",
            "warning",
            "voice.api.continue_in_text.failed",
            new { interviewId = id, reason, status = interview.Status },
            timestamp: clock.GetUtcNow());

        if (interview.Channel == InterviewChannels.Text)
        {
            return InvalidState<InterviewEnvelope>("This interview is already a text interview.");
        }

        if (interview.Status != InterviewStatuses.Active)
        {
            ContinueFailed("not_active");
            return InvalidState<InterviewEnvelope>("This interview isn't active.");
        }

        var turnRows = await db.InterviewTurns
            .AsNoTracking()
            .Where(turn => turn.InterviewId == interview.Id)
            .OrderBy(turn => turn.Sequence)
            .ToListAsync(ct);
        var newest = turnRows.LastOrDefault();
        var closed = turnRows.Any(turn => turn.CompetencyKey == BehavioralThemes.ClosingKey && turn.Answer is not null);

        OpeningTurnDraft? opening = null;
        TurnDecision? decision = null;
        try
        {
            if (newest is null)
            {
                opening = await turns.GenerateOpeningAsync(interview, ct);
            }
            else if (newest.Answer is not null && !closed)
            {
                decision = await turns.GenerateNextDecisionAsync(interview, newest, newest.Answer, ct);
            }
        }
        catch (AiException error)
        {
            ContinueFailed("ai_provider_error");
            return new DocumentOutcome<InterviewEnvelope>.AiFailed(error);
        }

        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var affected = await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE interviews
            SET channel = 'text', updated_at = {now}
            WHERE id = {id} AND user_id = {db.RequireUserId()} AND status = 'active' AND channel = 'voice'
            """,
            ct);
        await db.Entry(interview).ReloadAsync(ct);
        if (affected == 0)
        {
            await transaction.RollbackAsync(ct);
            ContinueFailed("state_conflict");
            return interview.Channel == InterviewChannels.Text
                ? InvalidState<InterviewEnvelope>("This interview is already a text interview.")
                : InvalidState<InterviewEnvelope>("This interview isn't active.");
        }

        if (opening is not null)
        {
            db.InterviewTurns.Add(new InterviewTurn
            {
                Id = Guid.NewGuid(),
                InterviewId = interview.Id,
                Sequence = 1,
                Question = opening.Question,
                CompetencyKey = opening.CompetencyKey,
                IsFollowUp = opening.IsFollowUp,
                QuestionType = opening.QuestionType,
                CreatedAt = now,
            });
        }
        else if (decision is not null && newest is not null)
        {
            db.InterviewTurns.Add(new InterviewTurn
            {
                Id = Guid.NewGuid(),
                InterviewId = interview.Id,
                Sequence = newest.Sequence + 1,
                Question = decision.Question,
                CompetencyKey = decision.CompetencyKey,
                IsFollowUp = decision.IsFollowUp,
                QuestionType = decision.QuestionType,
                CreatedAt = now,
            });
        }

        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            await transaction.RollbackAsync(ct);
            ContinueFailed("unique_conflict");
            await db.Entry(interview).ReloadAsync(ct);
            return interview.Channel == InterviewChannels.Text
                ? InvalidState<InterviewEnvelope>("This interview is already a text interview.")
                : InvalidState<InterviewEnvelope>("This interview isn't active.");
        }

        var paused = false;
        if (closed)
        {
            await turns.EndAsync(interview, now, CancellationToken.None);
        }
        else if (await budget.IsOverReservedAsync(interview, ct))
        {
            await PauseForBudgetAsync(interview, ct);
            paused = true;
            voiceLog.Write(
                "api",
                "warning",
                "voice.api.usage.overrun",
                new { interviewId = id, reason = "budget", paused = true },
                timestamp: clock.GetUtcNow());
        }

        if (wasVoice)
        {
            voiceLog.Write(
                "api",
                "info",
                "voice.api.continue_in_text.succeeded",
                new
                {
                    interviewId = id,
                    paused,
                    hasOpening = opening is not null,
                    turnIndex = decision is not null && newest is not null ? newest.Sequence + 1 : 1,
                },
                timestamp: clock.GetUtcNow());
        }

        return Ok(await EnvelopeAsync(interview, ct));
    }

    public Task WriteSweepAsync(CancellationToken ct) => sweep.RunAsync(ct);

    public async Task<DocumentOutcome<InterviewEnvelope>> PauseAsync(Guid id, CancellationToken ct)
    {
        await WriteSweepAsync(ct);
        var interview = await FindAsync(id, ct);
        if (interview is null)
        {
            return NotFound<InterviewEnvelope>();
        }

        if (interview.Status != InterviewStatuses.Active)
        {
            return InvalidState<InterviewEnvelope>("Only an active interview can pause.");
        }

        var now = clock.GetUtcNow();
        var activeSeconds = GappedActiveSeconds(interview, now);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // The conditional update is the single-winner claim; only the winner releases the reservation.
        var affected = await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE interviews
            SET status = 'paused', paused_reason = NULL, active_seconds = {activeSeconds},
                last_seen_at = {now}, last_checkpoint_at = {now}, updated_at = {now}
            WHERE id = {id} AND user_id = {db.RequireUserId()} AND status = 'active'
            """,
            ct);
        await db.Entry(interview).ReloadAsync(ct);
        if (affected == 0)
        {
            await transaction.RollbackAsync(ct);
            return InvalidState<InterviewEnvelope>("Only an active interview can pause.");
        }

        await budget.ReleaseAsync(interview, ct);
        await transaction.CommitAsync(ct);

        return Ok(await EnvelopeAsync(interview, ct));
    }

    public async Task<DocumentOutcome<InterviewEnvelope>> ResumeAsync(Guid id, CancellationToken ct)
    {
        var interview = await sweep.RunStaleOnlyAsync(id, ct);
        if (interview is null)
        {
            return NotFound<InterviewEnvelope>();
        }

        var now = clock.GetUtcNow();
        if (interview.Status != InterviewStatuses.Expired
            && OpenStatuses.Contains(interview.Status)
            && now - interview.LastCheckpointAt > ResumeWindow)
        {
            await using var expiredTransaction = await db.Database.BeginTransactionAsync(ct);
            // Only the request whose conditional update flips the read status expires and releases it.
            var expired = await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE interviews SET status = 'expired', expired_at = {now}, updated_at = {now}
                WHERE id = {id} AND user_id = {db.RequireUserId()} AND status = {interview.Status}
                """,
                ct);
            await db.Entry(interview).ReloadAsync(ct);
            if (expired > 0)
            {
                await budget.ReleaseAsync(interview, ct);
            }

            await expiredTransaction.CommitAsync(ct);
            if (interview.Status == InterviewStatuses.Expired)
            {
                return Failed<InterviewEnvelope>(InterviewErrors.ResumeExpired);
            }
        }

        if (interview.Status is not (InterviewStatuses.Paused or InterviewStatuses.Interrupted))
        {
            return InvalidState<InterviewEnvelope>("Only a paused or interrupted interview can resume.");
        }

        var elapsedMinutes = (int)Math.Ceiling(interview.ActiveSeconds / 60m);
        var remainingMinutes = Math.Max(1, interview.DurationLimitMinutes - elapsedMinutes);
        if (!await budget.FitsAsync(budget.ReservationCost(remainingMinutes, interview.Channel), ct))
        {
            return Failed<InterviewEnvelope>(InterviewErrors.BudgetLimitReached);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // The conditional update is the single-winner claim, so only the winner re-reserves.
        var affected = await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE interviews
            SET status = 'active', paused_reason = NULL, last_seen_at = {now},
                last_checkpoint_at = {now}, updated_at = {now}
            WHERE id = {id} AND user_id = {db.RequireUserId()} AND status IN ('paused','interrupted')
            """,
            ct);
        await db.Entry(interview).ReloadAsync(ct);
        if (affected == 0)
        {
            await transaction.RollbackAsync(ct);
            return InvalidState<InterviewEnvelope>("Only a paused or interrupted interview can resume.");
        }

        await budget.ReserveAsync(interview, remainingMinutes, ct);
        await transaction.CommitAsync(ct);

        return Ok(await EnvelopeAsync(interview, ct));
    }

    public async Task<DocumentOutcome<CompleteInterviewResponse>> CompleteAsync(Guid id, CancellationToken ct)
    {
        await WriteSweepAsync(ct);
        var interview = await FindAsync(id, ct);
        if (interview is null)
        {
            return NotFound<CompleteInterviewResponse>();
        }

        if (interview.Status == InterviewStatuses.Abandoned)
        {
            return InvalidState<CompleteInterviewResponse>("This interview is already closed.");
        }

        // A retried complete is idempotent: it returns the current envelope and the latest report status.
        if (interview.Status == InterviewStatuses.Ended)
        {
            return Ok(await CompleteResponseAsync(
                interview,
                await LatestReportStatusAsync(interview.Id, ct),
                ct));
        }

        if (!ClosedOrExpiredStatuses.Contains(interview.Status))
        {
            return InvalidState<CompleteInterviewResponse>("This interview is already closed.");
        }

        var now = clock.GetUtcNow();
        var activeSeconds = interview.Status == InterviewStatuses.Active
            ? GappedActiveSeconds(interview, now, interview.DurationLimitMinutes * 60)
            : interview.ActiveSeconds;

        // The conditional update is the single-winner claim; only the winner generates a report (R5).
        var affected = await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE interviews
            SET status = 'ended', ended_at = {now}, paused_reason = NULL,
                last_checkpoint_at = {now}, updated_at = {now}, active_seconds = {activeSeconds}
            WHERE id = {id} AND user_id = {db.RequireUserId()} AND status IN ('ready','active','paused','interrupted','expired')
            """,
            ct);

        await db.Entry(interview).ReloadAsync(ct);
        if (affected == 0)
        {
            if (interview.Status is InterviewStatuses.Abandoned or not InterviewStatuses.Ended)
            {
                return InvalidState<CompleteInterviewResponse>("This interview is already closed.");
            }

            return Ok(await CompleteResponseAsync(
                interview,
                await LatestReportStatusAsync(interview.Id, ct),
                ct));
        }

        // The end is committed, so the report finishes even when the request that ended it goes away.
        var report = await reports.GenerateAsync(interview, CancellationToken.None);
        return Ok(await CompleteResponseAsync(interview, report.Status, ct));
    }

    public async Task<DocumentOutcome<InterviewEnvelope>> AbandonAsync(Guid id, CancellationToken ct)
    {
        await WriteSweepAsync(ct);
        var interview = await FindAsync(id, ct);
        if (interview is null)
        {
            return NotFound<InterviewEnvelope>();
        }

        if (!ClosedOrExpiredStatuses.Contains(interview.Status))
        {
            return InvalidState<InterviewEnvelope>("This interview is already closed.");
        }

        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // The conditional update is the single-winner claim, so an end that already won is never overwritten.
        var affected = await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE interviews
            SET status = 'abandoned', abandoned_at = {now}, paused_reason = NULL,
                last_checkpoint_at = {now}, updated_at = {now}
            WHERE id = {id} AND user_id = {db.RequireUserId()} AND status IN ('ready','active','paused','interrupted','expired')
            """,
            ct);
        await db.Entry(interview).ReloadAsync(ct);
        if (affected == 0)
        {
            await transaction.RollbackAsync(ct);
            return InvalidState<InterviewEnvelope>("This interview is already closed.");
        }

        await budget.ReleaseAsync(interview, ct);
        await transaction.CommitAsync(ct);

        return Ok(await EnvelopeAsync(interview, ct));
    }

    public async Task<DocumentOutcome<HeartbeatResult>> HeartbeatAsync(Guid id, CancellationToken ct)
    {
        await WriteSweepAsync(ct);
        var interview = await FindAsync(id, ct);
        if (interview is null)
        {
            return NotFound<HeartbeatResult>();
        }

        if (interview.Status != InterviewStatuses.Active)
        {
            return InvalidState<HeartbeatResult>("Only an active interview can heartbeat.");
        }

        var now = clock.GetUtcNow();
        var activeSeconds = GappedActiveSeconds(interview, now);

        var ended = activeSeconds >= interview.DurationLimitMinutes * 60;
        if (ended)
        {
            var affected = await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE interviews
                SET status = 'ended', ended_at = {now}, last_seen_at = {now},
                    last_checkpoint_at = {now}, updated_at = {now}, active_seconds = {activeSeconds}
                WHERE id = {interview.Id} AND user_id = {db.RequireUserId()} AND status = 'active'
                """,
                ct);
            await db.Entry(interview).ReloadAsync(ct);
            if (affected > 0)
            {
                // The end is committed, so the report finishes even when the request that ended it goes away.
                await reports.GenerateAsync(interview, CancellationToken.None);
            }
        }
        else
        {
            // The timestamp write is conditional so a concurrent transition is never overwritten.
            var affected = await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE interviews
                SET last_seen_at = {now}, last_checkpoint_at = {now}, updated_at = {now},
                    active_seconds = {activeSeconds}
                WHERE id = {interview.Id} AND user_id = {db.RequireUserId()} AND status = 'active'
                """,
                ct);
            await db.Entry(interview).ReloadAsync(ct);
            if (affected == 0)
            {
                return InvalidState<HeartbeatResult>("Only an active interview can heartbeat.");
            }
        }

        return new DocumentOutcome<HeartbeatResult>.Ok(
            new HeartbeatResult(ended, ended ? await EnvelopeAsync(interview, ct) : null));
    }

    public async Task<DocumentOutcome<InterviewDetail>> GetAsync(Guid id, CancellationToken ct)
    {
        await WriteSweepAsync(ct);
        var interview = await FindAsync(id, ct);
        if (interview is null)
        {
            return NotFound<InterviewDetail>();
        }

        return new DocumentOutcome<InterviewDetail>.Ok(
            await InterviewDetailReader.DetailAsync(
                db,
                interview,
                await budget.ReservationPhpAsync(id, ct),
                ct));
    }

    public async Task<DocumentOutcome<IReadOnlyList<InterviewHistoryItem>>> ListAsync(
        string? status,
        string? careerProfileKey,
        CancellationToken ct)
    {
        var filter = string.IsNullOrEmpty(status) ? "all" : status;
        var errors = new Dictionary<string, string[]>();
        if (filter is not ("all" or InterviewStatuses.Ended or InterviewStatuses.Abandoned or InterviewStatuses.Expired))
        {
            errors["status"] = ["Use all, ended, abandoned or expired."];
        }

        var profileKey = string.IsNullOrEmpty(careerProfileKey) ? null : careerProfileKey;
        if (profileKey is not null
            && !await db.CareerProfiles.AnyAsync(profile => profile.ProfileKey == profileKey, ct))
        {
            errors["careerProfileKey"] = ["Choose a career profile."];
        }

        if (errors.Count > 0)
        {
            return new DocumentOutcome<IReadOnlyList<InterviewHistoryItem>>.Invalid(errors);
        }

        await WriteSweepAsync(ct);
        var query = db.Interviews
            .AsNoTracking()
            .Where(interview => filter == "all" || interview.Status == filter);
        if (profileKey is not null)
        {
            query = query.Where(interview => interview.CareerProfileKey == profileKey);
        }

        // One row per Interview: each Interview is a row, and only the latest report version's status shows (R6).
        var rows = await query
            .OrderByDescending(interview => interview.CreatedAt)
        .ThenBy(interview => interview.Id)
            .Select(interview => new
            {
                Interview = interview,
                DisplayName = db.CareerProfileVersions
                    .Where(version => version.Id == interview.CareerProfileVersionId)
                    .Select(version => version.DisplayName)
                    .FirstOrDefault(),
                ReportStatus = db.InterviewReports
                    .Where(report => report.InterviewId == interview.Id)
                    .OrderByDescending(report => report.Version)
                    .Select(report => report.Status)
                    .FirstOrDefault(),
            })
            .ToListAsync(ct);

        var jobVersionIds = rows
            .Where(row => row.Interview.JobDescriptionVersionId.HasValue)
            .Select(row => row.Interview.JobDescriptionVersionId!.Value)
            .Distinct()
            .ToList();
        var resumeVersionIds = rows
            .Where(row => row.Interview.ResumeVersionId.HasValue)
            .Select(row => row.Interview.ResumeVersionId!.Value)
            .Distinct()
            .ToList();
        var jobs = await InterviewDetailReader.JobsAsync(db, jobVersionIds, ct);
        var resumes = await InterviewDetailReader.ResumesAsync(db, resumeVersionIds, ct);

        return new DocumentOutcome<IReadOnlyList<InterviewHistoryItem>>.Ok(
            rows
                .Select(row =>
                {
                    var job = row.Interview.JobDescriptionVersionId is { } jobVersionId
                        && jobs.TryGetValue(jobVersionId, out var jobDocument)
                            ? jobDocument
                            : null;
                    var resume = row.Interview.ResumeVersionId is { } resumeVersionId
                        && resumes.TryGetValue(resumeVersionId, out var resumeDocument)
                            ? resumeDocument
                            : null;

                    return new InterviewHistoryItem(
                        row.Interview.Id,
                        row.Interview.Status,
                        row.Interview.CareerProfileKey,
                        row.DisplayName ?? row.Interview.CareerProfileKey,
                        row.Interview.TargetLevel,
                        row.Interview.Mode,
                        row.Interview.Channel,
                        row.Interview.DurationLimitMinutes,
                        row.Interview.ActiveSeconds,
                        row.Interview.EndedAt ?? row.Interview.AbandonedAt ?? row.Interview.ExpiredAt,
                        row.Interview.CreatedAt,
                        row.Interview.UpdatedAt,
                        row.ReportStatus,
                        row.Interview.JobDescriptionVersionId,
                        job?.Name,
                        job?.VersionNumber,
                        row.Interview.ResumeVersionId,
                        resume?.Name,
                        resume?.VersionNumber,
                        InterviewViews.ResumeExpiresAt(
                            row.Interview.Status,
                            row.Interview.LastCheckpointAt),
                        row.Interview.Format);
                })
                .ToList());
    }

    private static Dictionary<string, string[]> Validate(CreateInterviewInput input)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(input.CareerProfileKey))
        {
            errors["careerProfileKey"] = ["Choose a career profile."];
        }

        if (input.TargetLevel is not (
            InterviewTargetLevels.Junior
            or InterviewTargetLevels.Mid
            or InterviewTargetLevels.Senior
            or InterviewTargetLevels.Architect
            or InterviewTargetLevels.AiAssessed))
        {
            errors["targetLevel"] = ["Choose a target level."];
        }

        if (input.Mode is not (InterviewModes.Interview or InterviewModes.Learning))
        {
            errors["mode"] = ["Choose interview or learning."];
        }

        if (input.Channel is not (InterviewChannels.Text or InterviewChannels.Voice))
        {
            errors["channel"] = ["Choose text or voice."];
        }
        // Voice is accepted; its consent gate runs at start.

        if (input.DurationLimitMinutes is { } duration && duration is not (15 or 30 or 45 or 60 or 90 or 120))
        {
            errors["durationLimitMinutes"] = ["Choose a duration."];
        }

        if (input.TargetRoleTitle?.Trim() is { Length: > 200 })
        {
            errors["targetRoleTitle"] = ["Use at most 200 characters."];
        }

        if (input.Format is not (null or InterviewFormats.Standard or InterviewFormats.DesignRound))
        {
            errors["format"] = ["Choose Standard or Design round."];
        }

        if (input.Format != InterviewFormats.DesignRound)
        {
            return errors;
        }

        if (input.Channel != InterviewChannels.Text)
        {
            errors["channel"] = ["A design round is text only."];
        }

        if (input.DurationLimitMinutes is not (null or 30 or 45 or 60))
        {
            errors["durationLimitMinutes"] = ["Choose 30, 45 or 60 minutes for a design round."];
        }

        if (input.TargetLevel is not (
            InterviewTargetLevels.Mid or InterviewTargetLevels.Senior or InterviewTargetLevels.Architect))
        {
            errors["targetLevel"] = ["A design round needs Mid-level, Senior or Architect."];
        }

        return errors;
    }

    private static JobDescriptionAnalysis? ReadCompletedAnalysis(JobDescriptionVersion? version)
    {
        if (version is not { AnalysisStatus: AnalysisStatuses.Completed, Analysis: { } json })
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<JobDescriptionAnalysis>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static IReadOnlyList<string> SkillKeys(IReadOnlyList<Skill>? skills) =>
        (skills ?? [])
            .Select(skill => skill.SkillKey)
            .Where(key => !string.IsNullOrEmpty(key))
            .Select(key => key!)
            .ToList();

    private static string ResolveRoleTitle(
        string? requested,
        JobDescription? job,
        JobDescriptionAnalysis? analysis,
        string profileDisplayName)
    {
        if (!string.IsNullOrEmpty(requested))
        {
            return requested;
        }

        if (!string.IsNullOrWhiteSpace(job?.Title))
        {
            return job.Title!;
        }

        return string.IsNullOrWhiteSpace(analysis?.Title) ? profileDisplayName : analysis.Title!;
    }

    private Task<int> ClaimActiveAsync(Guid id, DateTimeOffset now, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync(
            $"""
            UPDATE interviews
            SET status = 'active', started_at = {now}, last_seen_at = {now},
                last_checkpoint_at = {now}, updated_at = {now}
            WHERE id = {id} AND user_id = {db.RequireUserId()} AND status = 'ready'
            """,
            ct);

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

    private async Task<CompleteInterviewResponse> CompleteResponseAsync(
        Interview interview,
        string? reportStatus,
        CancellationToken ct)
    {
        var latestTurn = await db.InterviewTurns
            .AsNoTracking()
            .Where(turn => turn.InterviewId == interview.Id)
            .OrderByDescending(turn => turn.Sequence)
            .FirstOrDefaultAsync(ct);
        IReadOnlyList<TurnHintView> latestHints = latestTurn is null
            ? []
            : await InterviewDetailReader.HintsForTurnAsync(db, latestTurn.Id, ct);

        return new CompleteInterviewResponse(
            await InterviewDetailReader.DetailAsync(
                db,
                interview,
                await budget.ReservationPhpAsync(interview.Id, ct),
                ct),
            latestTurn is null ? null : InterviewViews.Turn(latestTurn, latestHints),
            true,
            reportStatus);
    }

    private Task<string?> LatestReportStatusAsync(Guid interviewId, CancellationToken ct) =>
        db.InterviewReports
            .AsNoTracking()
            .Where(report => report.InterviewId == interviewId)
            .OrderByDescending(report => report.Version)
            .Select(report => report.Status)
            .FirstOrDefaultAsync(ct);

    private Task<Interview?> FindAsync(Guid id, CancellationToken ct) =>
        db.Interviews.FirstOrDefaultAsync(interview => interview.Id == id, ct);

    private static int GappedActiveSeconds(Interview interview, DateTimeOffset now, int? capSeconds = null)
    {
        if (interview.LastSeenAt is not { } lastSeen)
        {
            return interview.ActiveSeconds;
        }

        var gap = (int)Math.Clamp((now - lastSeen).TotalSeconds, 0, 60);
        var total = interview.ActiveSeconds + gap;
        return capSeconds is { } cap ? Math.Min(total, cap) : total;
    }

    private async Task PauseForBudgetAsync(Interview interview, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var affected = await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE interviews
            SET status = 'paused', paused_reason = 'budget', last_seen_at = {now},
                last_checkpoint_at = {now}, updated_at = {now}
            WHERE id = {interview.Id} AND user_id = {db.RequireUserId()} AND status = 'active'
            """,
            ct);
        if (affected == 0)
        {
            await transaction.RollbackAsync(ct);
            await db.Entry(interview).ReloadAsync(ct);
            return;
        }

        await db.Entry(interview).ReloadAsync(ct);
        await budget.ReleaseAsync(interview, ct);
        await transaction.CommitAsync(ct);
    }

    private static bool IsOneOpenViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "ux_interviews_one_open",
        };

    private static bool IsOpeningTurnConflict(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "ix_interview_turns_interview_id_sequence",
        };

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    private static DocumentOutcome<T> Failed<T>((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(error.Status, error.Code, error.Detail);

    private static DocumentOutcome<T> NotFound<T>() => Failed<T>(InterviewErrors.NotFound);

    private static DocumentOutcome<T> InvalidState<T>(string detail) => Failed<T>(InterviewErrors.InvalidState(detail));

    private static DocumentOutcome<T> Ok<T>(T value) => new DocumentOutcome<T>.Ok(value);
}
