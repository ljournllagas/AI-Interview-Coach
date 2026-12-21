using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Drills;
using InterviewCoach.Domain.Drills;
using InterviewCoach.Infrastructure.Persistence;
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
            return new DocumentOutcome<InterviewDrillProgressView>.Ok(View(row));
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
            return new DocumentOutcome<InterviewDrillProgressView>.Ok(View(created));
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
            return new DocumentOutcome<InterviewDrillProgressView>.Ok(View(winner));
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

    private static InterviewDrillProgressView View(InterviewDrillProgress row) =>
        new(row.ProfileKey, row.DrillId, row.CompetencyKey, row.Rating, row.UpdatedAt);

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: "23505" };

    private static DocumentOutcome<T> Failed<T>((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(error.Status, error.Code, error.Detail);

    private static DocumentOutcome<T> Invalid<T>(string field, string message) =>
        new DocumentOutcome<T>.Invalid(new Dictionary<string, string[]> { [field] = [message] });
}
