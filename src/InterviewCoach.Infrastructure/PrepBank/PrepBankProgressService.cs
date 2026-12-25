using InterviewCoach.Application.Documents;
using InterviewCoach.Application.PrepBank;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.PrepBank;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.Progress;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InterviewCoach.Infrastructure.PrepBank;

public sealed class PrepBankProgressService(AppDbContext db, TimeProvider clock, PrepBankQueries prepBanks)
{
    public async Task<DocumentOutcome<IReadOnlyList<PrepBankProgressView>>> ListAsync(CancellationToken ct)
    {
        var rows = await db.PrepBankProgress.AsNoTracking().ToListAsync(ct);
        IReadOnlyList<PrepBankProgressView> views = rows
            .OrderBy(row => row.ProfileKey, StringComparer.Ordinal)
            .ThenBy(row => row.QuestionId, StringComparer.Ordinal)
            .Select(View)
            .ToList();
        return new DocumentOutcome<IReadOnlyList<PrepBankProgressView>>.Ok(views);
    }

    public async Task<DocumentOutcome<PrepBankProgressView>> UpsertAsync(
        string profileKey,
        string questionId,
        PrepBankProgressInput? input,
        CancellationToken ct)
    {
        var bank = await prepBanks.GetAsync(profileKey, ct);
        if (bank is null)
        {
            return Failed<PrepBankProgressView>(("CAREER_PROFILE_NOT_FOUND", "Career Profile not found."));
        }

        var item = bank.Items.FirstOrDefault(
            candidate => string.Equals(candidate.Id, questionId, StringComparison.Ordinal));
        if (item is null)
        {
            return Invalid<PrepBankProgressView>(new Dictionary<string, string[]>
            {
                ["questionId"] = ["Choose an interview prep question."],
            });
        }

        var errors = new Dictionary<string, string[]>();
        if (!PrepBankProgressRules.TryNormalizeRating(input?.Rating, out var rating))
        {
            errors["rating"] = ["Choose a rating."];
        }

        if (!PrepBankProgressRules.TryNormalizeAnswerDraft(input?.AnswerDraft, out var draft))
        {
            errors["answerDraft"] = ["Keep your draft answer to 2000 characters or fewer."];
        }

        if (input?.Saved is null)
        {
            errors["saved"] = ["Choose whether to save this question."];
        }

        if (errors.Count > 0)
        {
            return Invalid<PrepBankProgressView>(errors);
        }

        var rated = input!.Rated == true;
        var now = clock.GetUtcNow();
        var row = await db.PrepBankProgress.FirstOrDefaultAsync(
            existing => existing.ProfileKey == profileKey && existing.QuestionId == questionId,
            ct);
        if (row is not null)
        {
            Apply(row, bank.ProfileVersion, item.CompetencyKey, rating, draft, input!.Saved!.Value, rated, now);
            await db.SaveChangesAsync(ct);
            return await SavedAsync(row, ct);
        }

        var created = new PrepBankProgress
        {
            Id = Guid.NewGuid(),
            ProfileKey = profileKey,
            QuestionId = questionId,
            CreatedAt = now,
            UpdatedAt = now,
        };
        Apply(created, bank.ProfileVersion, item.CompetencyKey, rating, draft, input!.Saved!.Value, rated, now);
        db.PrepBankProgress.Add(created);
        try
        {
            await db.SaveChangesAsync(ct);
            return await SavedAsync(created, ct);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            // A concurrent insert won the unique key; drop the failed insert and update that row.
            db.Entry(created).State = EntityState.Detached;
            var winner = await db.PrepBankProgress.FirstOrDefaultAsync(
                existing => existing.ProfileKey == profileKey && existing.QuestionId == questionId,
                ct);
            if (winner is null)
            {
                throw;
            }

            Apply(winner, bank.ProfileVersion, item.CompetencyKey, rating, draft, input!.Saved!.Value, rated, now);
            await db.SaveChangesAsync(ct);
            return await SavedAsync(winner, ct);
        }
    }

    private async Task<DocumentOutcome<PrepBankProgressView>> SavedAsync(PrepBankProgress row, CancellationToken ct)
    {
        var nextReviewAt = await ReviewQueueService.NextReviewAtAsync(
            db,
            ReviewQueueRules.SourcePrepBank,
            row.QuestionId,
            row.Rating,
            row.RatedAt,
            ct);
        return new DocumentOutcome<PrepBankProgressView>.Ok(View(row) with { NextReviewAt = nextReviewAt });
    }

    private static void Apply(
        PrepBankProgress row,
        int profileVersion,
        string competencyKey,
        string? rating,
        string? draft,
        bool saved,
        bool rated,
        DateTimeOffset now)
    {
        var previousRating = row.Rating;
        row.ProfileVersion = profileVersion;
        row.CompetencyKey = competencyKey;
        row.AnswerDraft = draft;
        row.Saved = saved;
        row.UpdatedAt = now;
        if (rating is null)
        {
            row.Rating = null;
            row.RatedAt = null;
        }
        else if (rated || !string.Equals(previousRating, rating, StringComparison.Ordinal))
        {
            row.Rating = rating;
            row.RatedAt = now;
        }
        else
        {
            row.Rating = rating;
        }
    }

    private static PrepBankProgressView View(PrepBankProgress row) =>
        new(
            row.ProfileKey,
            row.ProfileVersion,
            row.QuestionId,
            row.CompetencyKey,
            row.Rating,
            row.AnswerDraft,
            row.Saved,
            row.UpdatedAt);

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: "23505" };

    private static DocumentOutcome<T> Failed<T>((string Code, string Detail) error) =>
        new DocumentOutcome<T>.Failed(404, error.Code, error.Detail);

    private static DocumentOutcome<T> Invalid<T>(Dictionary<string, string[]> errors) =>
        new DocumentOutcome<T>.Invalid(errors);
}
