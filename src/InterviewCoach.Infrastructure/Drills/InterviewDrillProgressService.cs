using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Drills;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.Drills;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.Progress;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InterviewCoach.Infrastructure.Drills;

public sealed class InterviewDrillProgressService(AppDbContext db, TimeProvider clock)
{
    public async Task<DocumentOutcome<IReadOnlyList<InterviewDrillProgressView>>> ListAsync(
        CancellationToken ct)
    {
        var rows = await db.InterviewDrillProgress.AsNoTracking().ToListAsync(ct);
        IReadOnlyList<InterviewDrillProgressView> views = rows
            .OrderBy(row => row.ProfileKey, StringComparer.Ordinal)
            .ThenBy(row => row.DrillId, StringComparer.Ordinal)
            .Select(View)
            .ToList();
        return new DocumentOutcome<IReadOnlyList<InterviewDrillProgressView>>.Ok(views);
    }

    public async Task<DocumentOutcome<InterviewDrillProgressView>> UpsertAsync(
        string profileKey,
        string drillId,
        InterviewDrillProgressInput? input,
        CancellationToken ct)
    {
        if (!InterviewDrillCatalog.HasProfile(profileKey))
        {
            return Failed<InterviewDrillProgressView>(InterviewDrillProgressErrors.ProfileNotFound);
        }

        var entry = InterviewDrillCatalog.Find(profileKey, drillId);
        if (entry is null)
        {
            return Invalid<InterviewDrillProgressView>("drillId", "Choose an interview drill.");
        }

        var rating = input?.Rating?.Trim();
        if (!InterviewDrillRatings.IsValid(rating))
        {
            return Invalid<InterviewDrillProgressView>("rating", "Choose a rating.");
        }

        var now = clock.GetUtcNow();
        var row = await db.InterviewDrillProgress.FirstOrDefaultAsync(
            item => item.ProfileKey == profileKey && item.DrillId == drillId, ct);
        if (row is not null)
        {
            row.Rating = rating!;
            row.CompetencyKey = entry.CompetencyKey;
            row.UpdatedAt = now;
            await db.SaveChangesAsync(ct);
            return await SavedAsync(row, ct);
        }

        var created = new InterviewDrillProgress
        {
            Id = Guid.NewGuid(),
            ProfileKey = profileKey,
            DrillId = drillId,
            CompetencyKey = entry.CompetencyKey,
            Rating = rating!,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.InterviewDrillProgress.Add(created);
        try
        {
            await db.SaveChangesAsync(ct);
            return await SavedAsync(created, ct);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            // A concurrent insert won the unique key; drop the failed insert and update that row.
            db.Entry(created).State = EntityState.Detached;
            var winner = await db.InterviewDrillProgress.FirstOrDefaultAsync(
                item => item.ProfileKey == profileKey && item.DrillId == drillId, ct);
            if (winner is null)
            {
                throw;
            }

            winner.Rating = rating!;
            winner.CompetencyKey = entry.CompetencyKey;
            winner.UpdatedAt = now;
            await db.SaveChangesAsync(ct);
            return await SavedAsync(winner, ct);
        }
    }

    public async Task<DocumentOutcome<bool>> ResetProfileAsync(string profileKey, CancellationToken ct)
    {
        if (!InterviewDrillCatalog.HasProfile(profileKey))
        {
            return Failed<bool>(InterviewDrillProgressErrors.ProfileNotFound);
        }

        await db.InterviewDrillProgress
            .Where(item => item.ProfileKey == profileKey)
            .ExecuteDeleteAsync(ct);
        return new DocumentOutcome<bool>.Ok(true);
    }

    public async Task<DocumentOutcome<IReadOnlyList<InterviewDrillDraftView>>> ListDraftsAsync(
        CancellationToken ct)
    {
        var rows = await db.InterviewDrillDrafts.AsNoTracking().ToListAsync(ct);
        IReadOnlyList<InterviewDrillDraftView> views = rows
            .OrderBy(row => row.ProfileKey, StringComparer.Ordinal)
            .ThenBy(row => row.DrillId, StringComparer.Ordinal)
            .Select(DraftView)
            .ToList();
        return new DocumentOutcome<IReadOnlyList<InterviewDrillDraftView>>.Ok(views);
    }

    /// <summary>
    /// Saves or clears the learner's answer draft for one drill. The rating row is untouched, so
    /// a draft never changes the rating time that spaced review and activity read.
    /// </summary>
    public async Task<DocumentOutcome<InterviewDrillDraftView>> SaveDraftAsync(
        string profileKey,
        string drillId,
        InterviewDrillDraftInput? input,
        CancellationToken ct)
    {
        if (!InterviewDrillCatalog.HasProfile(profileKey))
        {
            return Failed<InterviewDrillDraftView>(InterviewDrillProgressErrors.ProfileNotFound);
        }

        if (InterviewDrillCatalog.Find(profileKey, drillId) is null)
        {
            return Invalid<InterviewDrillDraftView>("drillId", "Choose an interview drill.");
        }

        if (!InterviewDrillDraftRules.TryNormalizeAnswerDraft(input?.AnswerDraft, out var draft))
        {
            return Invalid<InterviewDrillDraftView>(
                "answerDraft",
                $"Keep your draft answer to {InterviewDrillDraftRules.MaxAnswerDraftLength} characters or fewer.");
        }

        var row = await db.InterviewDrillDrafts.FirstOrDefaultAsync(
            item => item.ProfileKey == profileKey && item.DrillId == drillId, ct);
        if (draft is null)
        {
            if (row is not null)
            {
                db.InterviewDrillDrafts.Remove(row);
                await db.SaveChangesAsync(ct);
            }

            return new DocumentOutcome<InterviewDrillDraftView>.Ok(
                new InterviewDrillDraftView(profileKey, drillId, null, null));
        }

        var now = clock.GetUtcNow();
        if (row is not null)
        {
            row.AnswerDraft = draft;
            row.UpdatedAt = now;
            await db.SaveChangesAsync(ct);
            return new DocumentOutcome<InterviewDrillDraftView>.Ok(DraftView(row));
        }

        var created = new InterviewDrillDraft
        {
            Id = Guid.NewGuid(),
            ProfileKey = profileKey,
            DrillId = drillId,
            AnswerDraft = draft,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.InterviewDrillDrafts.Add(created);
        try
        {
            await db.SaveChangesAsync(ct);
            return new DocumentOutcome<InterviewDrillDraftView>.Ok(DraftView(created));
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            // A concurrent save won the unique key; drop the failed insert and update that row.
            db.Entry(created).State = EntityState.Detached;
            var winner = await db.InterviewDrillDrafts.FirstOrDefaultAsync(
                item => item.ProfileKey == profileKey && item.DrillId == drillId, ct);
            if (winner is null)
            {
                throw;
            }

            winner.AnswerDraft = draft;
            winner.UpdatedAt = now;
            await db.SaveChangesAsync(ct);
            return new DocumentOutcome<InterviewDrillDraftView>.Ok(DraftView(winner));
        }
    }

    private async Task<DocumentOutcome<InterviewDrillProgressView>> SavedAsync(
        InterviewDrillProgress row,
        CancellationToken ct)
    {
        var nextReviewAt = await ReviewQueueService.NextReviewAtAsync(
            db,
            ReviewQueueRules.SourceDrill,
            ReviewQueueRules.DrillKey(row.ProfileKey, row.DrillId),
            row.Rating,
            row.UpdatedAt,
            ct);
        return new DocumentOutcome<InterviewDrillProgressView>.Ok(View(row) with { NextReviewAt = nextReviewAt });
    }

    private static InterviewDrillDraftView DraftView(InterviewDrillDraft row) =>
        new(row.ProfileKey, row.DrillId, row.AnswerDraft, row.UpdatedAt);

    private static InterviewDrillProgressView View(InterviewDrillProgress row) =>
        new(row.ProfileKey, row.DrillId, row.CompetencyKey, row.Rating, row.UpdatedAt);

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: "23505" };

    private static DocumentOutcome<T> Failed<T>((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(error.Status, error.Code, error.Detail);

    private static DocumentOutcome<T> Invalid<T>(string field, string message) =>
        new DocumentOutcome<T>.Invalid(new Dictionary<string, string[]> { [field] = [message] });
}
