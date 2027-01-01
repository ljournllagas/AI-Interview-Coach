using InterviewCoach.Application.Auth;
using InterviewCoach.Application.Certificates;
using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Deletion;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Audit;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.Infrastructure.Leaderboards;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace InterviewCoach.Infrastructure.Deletion;

// Validate → R2 tombstone → R2 object deletes → one DB transaction (deletes + tombstone row + audit) (R2).
public sealed class DeletionService(
    AppDbContext db,
    IDocumentStorage storage,
    DeletionTombstoneWriter tombstones,
    InterviewSweep sweep,
    InterviewBudget budget,
    ICurrentUser currentUser,
    TimeProvider clock,
    LeaderboardMemberService leaderboardMembers,
    ILogger<DeletionService> logger)
{
    private const string Reserved = "reserved";
    private const string TombstoneFailedMessage = "Deletion tombstone write failed.";
    private const string FileDeleteFailedMessage = "Deletion file delete failed.";

    public async Task<DocumentOutcome<bool>> DeleteInterviewAsync(Guid id, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        await sweep.RunAsync(ct);
        var interview = await db.Interviews.FirstOrDefaultAsync(row => row.Id == id, ct);
        if (interview is null)
        {
            return Failed(InterviewErrors.NotFound);
        }

        if (interview.Status is not (InterviewStatuses.Ended or InterviewStatuses.Abandoned or InterviewStatuses.Expired))
        {
            return Failed(DeletionErrors.InterviewNotClosed);
        }

        var tombstone = await TombstoneAsync("interviews", "interview", id.ToString(), userId, ct);
        if (tombstone is null)
        {
            return Failed(DeletionErrors.TombstoneFailed);
        }

        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.Interviews.Remove(interview);
        await ClearUnusedVersionsAsync(interview, userId, ct);
        await InsertTombstoneRowAsync(tombstone.Value.Id, "interview", id.ToString(), tombstone.Value.Key, userId, now, ct);
        db.AuditEvents.Add(Audit("interview.deleted", "interview", id.ToString(), now, userId));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return Ok();
    }

    public async Task<DocumentOutcome<bool>> DeleteJobDescriptionAsync(Guid id, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var job = await db.JobDescriptions.FirstOrDefaultAsync(row => row.Id == id, ct);
        if (job is null)
        {
            return Failed(DocumentErrors.JobDescriptionNotFound);
        }

        var versions = await db.JobDescriptionVersions
            .AsNoTracking()
            .Where(version => version.JobDescriptionId == id)
            .ToListAsync(ct);
        var versionIds = versions.Select(version => version.Id).ToList();
        if (await db.Interviews.AnyAsync(interview =>
            interview.JobDescriptionVersionId != null
            && versionIds.Contains(interview.JobDescriptionVersionId.Value), ct))
        {
            return Failed(DeletionErrors.DocumentInUse);
        }

        var tombstone = await TombstoneAsync("job-descriptions", "job_description", id.ToString(), userId, ct);
        if (tombstone is null)
        {
            return Failed(DeletionErrors.TombstoneFailed);
        }

        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await PurgeCacheAsync(DocumentKinds.JobDescription, versions.Select(version => version.TextHash), userId, ct);
        db.JobDescriptions.Remove(job);
        await InsertTombstoneRowAsync(
            tombstone.Value.Id, "job_description", id.ToString(), tombstone.Value.Key, userId, now, ct);
        db.AuditEvents.Add(Audit("document.deleted", "job_description", id.ToString(), now, userId));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return Ok();
    }

    public async Task<DocumentOutcome<bool>> DeleteResumeAsync(Guid id, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var resume = await db.Resumes.FirstOrDefaultAsync(row => row.Id == id, ct);
        if (resume is null)
        {
            return Failed(DocumentErrors.ResumeNotFound);
        }

        var versions = await db.ResumeVersions
            .AsNoTracking()
            .Where(version => version.ResumeId == id)
            .ToListAsync(ct);
        var versionIds = versions.Select(version => version.Id).ToList();
        if (await db.Interviews.AnyAsync(interview =>
            interview.ResumeVersionId != null && versionIds.Contains(interview.ResumeVersionId.Value), ct))
        {
            return Failed(DeletionErrors.DocumentInUse);
        }

        var tombstone = await TombstoneAsync("resumes", "resume", id.ToString(), userId, ct);
        if (tombstone is null)
        {
            return Failed(DeletionErrors.TombstoneFailed);
        }

        if (!await DeleteObjectsAsync(versions.Select(version => version.R2ObjectKey), ct))
        {
            return Failed(DeletionErrors.StorageFailed);
        }

        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await PurgeCacheAsync(DocumentKinds.Resume, versions.Select(version => version.TextHash), userId, ct);
        db.Resumes.Remove(resume);
        await InsertTombstoneRowAsync(tombstone.Value.Id, "resume", id.ToString(), tombstone.Value.Key, userId, now, ct);
        db.AuditEvents.Add(Audit("document.deleted", "resume", id.ToString(), now, userId));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return Ok();
    }

    public async Task<DocumentOutcome<bool>> DeleteCertificateAsync(Guid id, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        if (!await db.Certificates.AnyAsync(row => row.Id == id, ct))
        {
            return Failed(CertificateErrors.NotFound);
        }

        var tombstone = await TombstoneAsync("certificates", "certificate", id.ToString(), userId, ct);
        if (tombstone is null)
        {
            return Failed(DeletionErrors.TombstoneFailed);
        }

        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Another delete, or delete all, can remove the row after the check above.
        if (await db.Certificates.Where(row => row.Id == id).ExecuteDeleteAsync(ct) == 0)
        {
            return Failed(CertificateErrors.NotFound);
        }

        await InsertTombstoneRowAsync(tombstone.Value.Id, "certificate", id.ToString(), tombstone.Value.Key, userId, now, ct);
        db.AuditEvents.Add(Audit("certificate.deleted", "certificate", id.ToString(), now, userId));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return Ok();
    }

    public async Task<DocumentOutcome<bool>> DeleteAllAsync(CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var allId = Guid.NewGuid();
        var tombstone = await TombstoneAsync("all", "all", allId.ToString(), userId, ct);
        if (tombstone is null)
        {
            return Failed(DeletionErrors.TombstoneFailed);
        }

        var resumeKeys = await db.ResumeVersions
            .AsNoTracking()
            .Select(version => version.R2ObjectKey)
            .ToListAsync(ct);
        if (!await DeleteObjectsAsync(resumeKeys, ct))
        {
            return Failed(DeletionErrors.StorageFailed);
        }

        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await ScoreEventWriter.LockAsync(db, userId, ct);
        // Stops a follow, kudos or challenge that this user sends during the deletion.
        await SocialLocks.LockAsync(db, userId, ct);

        // Reservations are released before the interviews that hold them are deleted (R5).
        var reserved = (await db.AiUsageLedger
            .Where(entry => entry.ReservationStatus == Reserved)
            .Select(entry => entry.Id)
            .ToListAsync(ct)).ToHashSet();
        var interviews = await db.Interviews.ToListAsync(ct);
        foreach (var interview in interviews.Where(interview =>
            interview.ReservationLedgerEntryId is { } entryId && reserved.Contains(entryId)))
        {
            await budget.ReleaseAsync(interview, ct);
        }

        // A passed challenge counts as seen, so that it cannot earn Signal Points again (R11).
        var passed = CodingStatus.ToWire(CodeExecutionStatus.Passed);
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO coding_solution_views (user_id, career_profile_key, challenge_key, first_viewed_at)
            SELECT DISTINCT user_id, career_profile_key, challenge_key, {now}::timestamptz FROM coding_attempts
            WHERE user_id = {userId} AND status = {passed} AND passed_tests = total_tests
            ON CONFLICT DO NOTHING
            """, ct);
        // Before the Score Events: a completion in progress holds its challenge row, and its bonus must not stay.
        await db.RivalChallenges.IgnoreQueryFilters()
            .Where(row => row.UserId == userId || row.ReceiverUserId == userId)
            .ExecuteDeleteAsync(ct);
        await db.LeaderboardKudos.ExecuteDeleteAsync(ct);
        await db.LeaderboardFollows.ExecuteDeleteAsync(ct);
        await db.LeaderboardBlocks.ExecuteDeleteAsync(ct);
        await db.ScoreEvents.ExecuteDeleteAsync(ct);
        // Only the reports this user made; the query filter keys on the reporter.
        await db.LeaderboardNameReports.ExecuteDeleteAsync(ct);
        await ResetLeaderboardMemberAsync(userId, now, ct);

        await db.SkillAssessments.ExecuteDeleteAsync(ct);
        await db.CodingAttempts.ExecuteDeleteAsync(ct);
        await db.StudyWorkspaces.ExecuteDeleteAsync(ct);
        await db.InterviewDrillProgress.ExecuteDeleteAsync(ct);
        await db.InterviewDrillDrafts.ExecuteDeleteAsync(ct);
        await db.PrepBankProgress.ExecuteDeleteAsync(ct);
        await db.ProjectProgressItems.ExecuteDeleteAsync(ct);
        await db.KnowledgeCheckAttempts.ExecuteDeleteAsync(ct);
        await db.Certificates.ExecuteDeleteAsync(ct);
        await db.JobInterviewQuestions.ExecuteDeleteAsync(ct);
        await db.JobInterviews.ExecuteDeleteAsync(ct);
        await db.GlossaryTermProgresses.ExecuteDeleteAsync(ct);
        await db.AnswerCoachEvaluations.ExecuteDeleteAsync(ct);
        await db.AnswerCoachAttempts.ExecuteDeleteAsync(ct);
        await db.ReviewCompletions.ExecuteDeleteAsync(ct);
        await db.ContentReports.ExecuteDeleteAsync(ct);
        await db.LearningPlanItems.ExecuteDeleteAsync(ct);
        await db.LearningRecommendationSources.ExecuteDeleteAsync(ct);
        await db.LearningRecommendations.ExecuteDeleteAsync(ct);
        db.UserCareerProfiles.RemoveRange(await db.UserCareerProfiles.ToListAsync(ct));
        db.UserGeminiApiKeys.RemoveRange(await db.UserGeminiApiKeys.ToListAsync(ct));

        db.Interviews.RemoveRange(interviews);
        await db.SaveChangesAsync(ct);

        db.JobDescriptions.RemoveRange(await db.JobDescriptions.ToListAsync(ct));
        db.Resumes.RemoveRange(await db.Resumes.ToListAsync(ct));
        await db.DocumentAnalysisCache.ExecuteDeleteAsync(ct);

        var profile = await db.DeveloperProfiles.FirstAsync(ct);
        profile.DisplayName = null;
        profile.CurrentRole = null;
        profile.YearsExperience = null;
        profile.DefaultTargetLevel = null;
        profile.UpdatedAt = now;

        var settings = await db.AppSettings.FirstAsync(ct);
        settings.ThemePreference = "system";
        settings.MonthlyBudgetPhp = 1000m;
        settings.DefaultDurationMinutes = 30;
        settings.AiConsentAt = null;
        settings.AiConsentVersion = null;
        settings.AiConsentWithdrawnAt = null;
        settings.VoiceConsentAt = null;
        settings.VoiceConsentVersion = null;
        settings.VoiceConsentWithdrawnAt = null;
        settings.TourSeenAt = null;
        settings.WhatsNewSeenId = null;
        settings.UpdatedAt = now;

        var user = await db.Users.FirstAsync(row => row.Id == userId, ct);
        user.LimitedModeAcknowledgedAt = null;
        user.OnboardingCompletedAt = null;
        user.AppManagedKeyEnabled = user.IsLegacyOwner;
        user.UpdatedAt = now;

        await InsertTombstoneRowAsync(allId, "all", allId.ToString(), tombstone.Value.Key, userId, now, ct);
        db.AuditEvents.Add(Audit("data.deleted", "all", allId.ToString(), now, userId));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return Ok();
    }

    public async Task<DocumentOutcome<bool>> DeleteAccountAsync(CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var user = await db.Users.FirstOrDefaultAsync(row => row.Id == userId, ct);
        if (user is null)
        {
            return Failed((404, "ACCOUNT_NOT_FOUND", "Account not found."));
        }

        var tombstone = await TombstoneAsync("accounts", "account", userId.ToString(), userId, ct);
        if (tombstone is null)
        {
            return Failed(DeletionErrors.TombstoneFailed);
        }

        var resumeKeys = await db.ResumeVersions
            .AsNoTracking()
            .Select(version => version.R2ObjectKey)
            .ToListAsync(ct);
        if (!await DeleteObjectsAsync(resumeKeys, ct))
        {
            return Failed(DeletionErrors.StorageFailed);
        }

        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.Users.Remove(user);
        await InsertTombstoneRowAsync(tombstone.Value.Id, "account", userId.ToString(), tombstone.Value.Key, userId, now, ct);
        db.AuditEvents.Add(Audit("account.deleted", "account", userId.ToString(), now, userId));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return Ok();
    }

    // Visibility and name blocks stay, so that data deletion cannot undo a privacy choice or a block (R43).
    private async Task ResetLeaderboardMemberAsync(Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        // Lock the row before the name lock, the same order as a name report.
        var member = await db.LeaderboardMembers
            .FromSql($"SELECT * FROM leaderboard_members WHERE user_id = {userId} FOR UPDATE")
            .SingleOrDefaultAsync(ct);
        if (member is null)
        {
            return;
        }

        member.NameOption = "generated";
        member.GeneratedName = await leaderboardMembers.NewGeneratedNameAsync(ct);
        member.Nickname = null;
        member.NameChangeWindowStart = null;
        member.NoticeSeenAt = null;
        member.NameChangeCount = 0;
        member.NameResetPending = false;
        member.UpdatedAt = now;
    }

    private async Task ClearUnusedVersionsAsync(Interview interview, Guid userId, CancellationToken ct)
    {
        if (interview.JobDescriptionVersionId is { } jobVersionId
            && !await db.Interviews.AnyAsync(other =>
                other.Id != interview.Id && other.JobDescriptionVersionId == jobVersionId, ct))
        {
            await db.JobDescriptionVersions
                .Where(version => version.Id == jobVersionId && version.UserId == userId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(version => version.UsedAt, (_) => null), ct);
        }

        if (interview.ResumeVersionId is { } resumeVersionId
            && !await db.Interviews.AnyAsync(other =>
                other.Id != interview.Id && other.ResumeVersionId == resumeVersionId, ct))
        {
            await db.ResumeVersions
                .Where(version => version.Id == resumeVersionId && version.UserId == userId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(version => version.UsedAt, (_) => null), ct);
        }
    }

    private async Task PurgeCacheAsync(
        string kind,
        IEnumerable<string?> textHashes,
        Guid userId,
        CancellationToken ct)
    {
        var hashes = textHashes.Where(hash => hash is not null).Select(hash => hash!).Distinct().ToList();
        if (hashes.Count > 0)
        {
            await db.DocumentAnalysisCache
                .Where(entry => entry.Kind == kind
                    && entry.UserId == userId
                    && hashes.Contains(entry.TextHash))
                .ExecuteDeleteAsync(ct);
        }
    }

    private async Task<bool> DeleteObjectsAsync(IEnumerable<string> keys, CancellationToken ct)
    {
        foreach (var key in keys.Where(key => key.Length > 0).Distinct())
        {
            try
            {
                await storage.DeleteAsync(key, ct);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                logger.LogError(FileDeleteFailedMessage);
                return false;
            }
        }

        return true;
    }

    private async Task<(Guid Id, string Key)?> TombstoneAsync(
        string segment,
        string entityType,
        string entityId,
        Guid userId,
        CancellationToken ct)
    {
        try
        {
            return await tombstones.WriteAsync(segment, entityType, entityId, userId, ct);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogError(TombstoneFailedMessage);
            return null;
        }
    }

    private Task InsertTombstoneRowAsync(
        Guid id,
        string entityType,
        string entityId,
        string key,
        Guid userId,
        DateTimeOffset now,
        CancellationToken ct) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO deletion_tombstones (id, user_id, entity_type, entity_id, deleted_at, r2_ledger_key)
            VALUES ({id}, {userId}, {entityType}, {entityId}, {now}, {key})
            ON CONFLICT (entity_type, entity_id) DO NOTHING
            """,
            ct);

    private static AuditEvent Audit(
        string eventType,
        string subjectType,
        string subjectId,
        DateTimeOffset now,
        Guid userId) =>
        new()
        {
            EventType = eventType,
            SubjectType = subjectType,
            SubjectId = subjectId,
            UserId = userId,
            CreatedAt = now,
        };

    private static DocumentOutcome<bool> Ok() => new DocumentOutcome<bool>.Ok(true);

    private static DocumentOutcome<bool> Failed((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<bool>.Failed(error.Status, error.Code, error.Detail);
}
