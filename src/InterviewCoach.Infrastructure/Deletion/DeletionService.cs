using InterviewCoach.Application.Deletion;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Audit;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Interviews;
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
    TimeProvider clock,
    ILogger<DeletionService> logger)
{
    private const string Reserved = "reserved";
    private const string TombstoneFailedMessage = "Deletion tombstone write failed.";
    private const string FileDeleteFailedMessage = "Deletion file delete failed.";

    public async Task<DocumentOutcome<bool>> DeleteInterviewAsync(Guid id, CancellationToken ct)
    {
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

        var tombstone = await TombstoneAsync("interviews", "interview", id.ToString(), ct);
        if (tombstone is null)
        {
            return Failed(DeletionErrors.TombstoneFailed);
        }

        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.Interviews.Remove(interview);
        await ClearUnusedVersionsAsync(interview, ct);
        await InsertTombstoneRowAsync(tombstone.Value.Id, "interview", id.ToString(), tombstone.Value.Key, now, ct);
        db.AuditEvents.Add(Audit("interview.deleted", "interview", id.ToString(), now));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return Ok();
    }

    public async Task<DocumentOutcome<bool>> DeleteJobDescriptionAsync(Guid id, CancellationToken ct)
    {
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

        var tombstone = await TombstoneAsync("job-descriptions", "job_description", id.ToString(), ct);
        if (tombstone is null)
        {
            return Failed(DeletionErrors.TombstoneFailed);
        }

        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await PurgeCacheAsync(DocumentKinds.JobDescription, versions.Select(version => version.TextHash), ct);
        db.JobDescriptions.Remove(job);
        await InsertTombstoneRowAsync(
            tombstone.Value.Id, "job_description", id.ToString(), tombstone.Value.Key, now, ct);
        db.AuditEvents.Add(Audit("document.deleted", "job_description", id.ToString(), now));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return Ok();
    }

    public async Task<DocumentOutcome<bool>> DeleteResumeAsync(Guid id, CancellationToken ct)
    {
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

        var tombstone = await TombstoneAsync("resumes", "resume", id.ToString(), ct);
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
        await PurgeCacheAsync(DocumentKinds.Resume, versions.Select(version => version.TextHash), ct);
        db.Resumes.Remove(resume);
        await InsertTombstoneRowAsync(tombstone.Value.Id, "resume", id.ToString(), tombstone.Value.Key, now, ct);
        db.AuditEvents.Add(Audit("document.deleted", "resume", id.ToString(), now));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return Ok();
    }

    public async Task<DocumentOutcome<bool>> DeleteAllAsync(CancellationToken ct)
    {
        var allId = Guid.NewGuid();
        var tombstone = await TombstoneAsync("all", "all", allId.ToString(), ct);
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

        await db.SkillAssessments.ExecuteDeleteAsync(ct);
        await db.CodingAttempts.ExecuteDeleteAsync(ct);
        await db.StudyWorkspaces.ExecuteDeleteAsync(ct);
        await db.LearningPlanItems.ExecuteDeleteAsync(ct);
        await db.LearningRecommendationSources.ExecuteDeleteAsync(ct);
        await db.LearningRecommendations.ExecuteDeleteAsync(ct);

        db.Interviews.RemoveRange(interviews);
        await db.SaveChangesAsync(ct);

        db.JobDescriptions.RemoveRange(await db.JobDescriptions.ToListAsync(ct));
        db.Resumes.RemoveRange(await db.Resumes.ToListAsync(ct));
        await db.DocumentAnalysisCache.ExecuteDeleteAsync(ct);

        var profile = await db.DeveloperProfiles.FirstAsync(ct);
        profile.DisplayName = null;
        profile.CurrentRole = null;
        profile.YearsExperience = null;
        profile.DefaultCareerProfileKey = null;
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
        settings.UpdatedAt = now;

        await InsertTombstoneRowAsync(allId, "all", allId.ToString(), tombstone.Value.Key, now, ct);
        db.AuditEvents.Add(Audit("data.deleted", "all", allId.ToString(), now));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return Ok();
    }

    private async Task ClearUnusedVersionsAsync(Interview interview, CancellationToken ct)
    {
        if (interview.JobDescriptionVersionId is { } jobVersionId
            && !await db.Interviews.AnyAsync(other =>
                other.Id != interview.Id && other.JobDescriptionVersionId == jobVersionId, ct))
        {
            await db.JobDescriptionVersions
                .Where(version => version.Id == jobVersionId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(version => version.UsedAt, (_) => null), ct);
        }

        if (interview.ResumeVersionId is { } resumeVersionId
            && !await db.Interviews.AnyAsync(other =>
                other.Id != interview.Id && other.ResumeVersionId == resumeVersionId, ct))
        {
            await db.ResumeVersions
                .Where(version => version.Id == resumeVersionId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(version => version.UsedAt, (_) => null), ct);
        }
    }

    private async Task PurgeCacheAsync(string kind, IEnumerable<string?> textHashes, CancellationToken ct)
    {
        var hashes = textHashes.Where(hash => hash is not null).Select(hash => hash!).Distinct().ToList();
        if (hashes.Count > 0)
        {
            await db.DocumentAnalysisCache
                .Where(entry => entry.Kind == kind && hashes.Contains(entry.TextHash))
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
        CancellationToken ct)
    {
        try
        {
            return await tombstones.WriteAsync(segment, entityType, entityId, ct);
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
        DateTimeOffset now,
        CancellationToken ct) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO deletion_tombstones (id, entity_type, entity_id, deleted_at, r2_ledger_key)
            VALUES ({id}, {entityType}, {entityId}, {now}, {key})
            ON CONFLICT (entity_type, entity_id) DO NOTHING
            """,
            ct);

    private static AuditEvent Audit(string eventType, string subjectType, string subjectId, DateTimeOffset now) =>
        new()
        {
            EventType = eventType,
            SubjectType = subjectType,
            SubjectId = subjectId,
            CreatedAt = now,
        };

    private static DocumentOutcome<bool> Ok() => new DocumentOutcome<bool>.Ok(true);

    private static DocumentOutcome<bool> Failed((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<bool>.Failed(error.Status, error.Code, error.Detail);
}
