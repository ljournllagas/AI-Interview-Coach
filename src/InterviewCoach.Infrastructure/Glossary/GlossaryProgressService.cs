using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Glossary;
using InterviewCoach.Domain.Glossary;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InterviewCoach.Infrastructure.Glossary;

public sealed class GlossaryProgressService(AppDbContext db, TimeProvider clock)
{
    public async Task<DocumentOutcome<IReadOnlyList<GlossaryProgressView>>> ListAsync(CancellationToken ct)
    {
        var rows = await db.GlossaryTermProgresses.AsNoTracking().ToListAsync(ct);
        IReadOnlyList<GlossaryProgressView> views = rows
            .OrderBy(row => row.TermId, StringComparer.Ordinal)
            .Select(View)
            .ToList();
        return new DocumentOutcome<IReadOnlyList<GlossaryProgressView>>.Ok(views);
    }

    public async Task<DocumentOutcome<GlossaryProgressView>> UpsertAsync(
        string termId,
        GlossaryProgressInput? input,
        CancellationToken ct)
    {
        var trimmedTermId = termId?.Trim() ?? string.Empty;
        var knownTerm = GlossaryCatalog.All.Any(
            candidate => string.Equals(candidate.Id, trimmedTermId, StringComparison.Ordinal));
        if (!knownTerm)
        {
            return new DocumentOutcome<GlossaryProgressView>.Failed(
                GlossaryProgressErrors.TermNotFound.Status,
                GlossaryProgressErrors.TermNotFound.Code,
                GlossaryProgressErrors.TermNotFound.Detail);
        }

        if (!GlossaryTermProgressRules.TryNormalizeRating(input?.Rating, out var nextRating))
        {
            return new DocumentOutcome<GlossaryProgressView>.Invalid(new Dictionary<string, string[]>
            {
                ["rating"] = ["Choose a glossary rating."],
            });
        }

        var saved = input?.Saved ?? false;
        var now = clock.GetUtcNow();
        var row = await db.GlossaryTermProgresses.FirstOrDefaultAsync(
            existing => existing.TermId == trimmedTermId,
            ct);
        if (row is not null)
        {
            if (IsUnchanged(row, nextRating, saved))
            {
                return new DocumentOutcome<GlossaryProgressView>.Ok(View(row));
            }

            Apply(row, nextRating, saved, now);
            await db.SaveChangesAsync(ct);
            return new DocumentOutcome<GlossaryProgressView>.Ok(View(row));
        }

        var created = new GlossaryTermProgress
        {
            Id = Guid.NewGuid(),
            TermId = trimmedTermId,
            CreatedAt = now,
            UpdatedAt = now,
        };
        Apply(created, nextRating, saved, now);
        db.GlossaryTermProgresses.Add(created);
        try
        {
            await db.SaveChangesAsync(ct);
            return new DocumentOutcome<GlossaryProgressView>.Ok(View(created));
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            // A concurrent insert won the unique key; drop the failed insert and update that row.
            db.Entry(created).State = EntityState.Detached;
            var winner = await db.GlossaryTermProgresses.FirstOrDefaultAsync(
                existing => existing.TermId == trimmedTermId,
                ct);
            if (winner is null)
            {
                throw;
            }

            if (!IsUnchanged(winner, nextRating, saved))
            {
                Apply(winner, nextRating, saved, now);
                await db.SaveChangesAsync(ct);
            }

            return new DocumentOutcome<GlossaryProgressView>.Ok(View(winner));
        }
    }

    private static bool IsUnchanged(GlossaryTermProgress row, string? rating, bool saved) =>
        string.Equals(row.Rating, rating, StringComparison.Ordinal)
        && row.Saved == saved
        && (rating is null || row.RatedAt is not null);

    private static void Apply(GlossaryTermProgress row, string? rating, bool saved, DateTimeOffset now)
    {
        if (rating is null)
        {
            row.Rating = null;
            row.RatedAt = null;
        }
        else if (string.Equals(row.Rating, rating, StringComparison.Ordinal))
        {
            row.Rating = rating;
            row.RatedAt ??= now;
        }
        else
        {
            row.Rating = rating;
            row.RatedAt = now;
        }

        row.Saved = saved;
        row.UpdatedAt = now;
    }

    private static GlossaryProgressView View(GlossaryTermProgress row) =>
        new(row.TermId, row.Rating, row.RatedAt, row.Saved, row.UpdatedAt);

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: "23505" };
}
