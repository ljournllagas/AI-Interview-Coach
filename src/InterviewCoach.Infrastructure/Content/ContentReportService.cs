using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Content;
using InterviewCoach.Application.Documents;
using InterviewCoach.Domain.Content;
using InterviewCoach.Infrastructure.Drills;
using InterviewCoach.Infrastructure.Glossary;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.PrepBank;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Content;

// One report per user and item, at most 20 items a UTC day. No log line: a note can hold personal data.
public sealed class ContentReportService(
    AppDbContext db,
    PrepBankQueries prepBank,
    GlossaryQueries glossary,
    TimeProvider clock)
{
    private const int DailyLimit = 20;
    private const int MaxNoteLength = 500;
    private static readonly string[] Types = ["prep_bank", "interview_drill", "coding_challenge", "glossary_term"];
    private static readonly string[] Reasons = ["wrong", "unclear", "out_of_date", "broken_link"];

    public async Task<DocumentOutcome<bool>> SaveAsync(ContentReportInput? input, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        if (input?.ContentType is not { } type || !Types.Contains(type))
        {
            errors["contentType"] = ["Choose a content type from the list."];
        }

        if (input?.Reason is not { } reason || !Reasons.Contains(reason))
        {
            errors["reason"] = ["Choose a reason from the list."];
        }

        if (input?.Note?.Length > MaxNoteLength)
        {
            errors["note"] = ["Keep the note to 500 characters or fewer."];
        }
        else if (input?.Note?.Contains('\0') == true)
        {
            // PostgreSQL cannot store this character.
            errors["note"] = ["Remove the hidden characters from the note."];
        }

        if (errors.Count > 0)
        {
            return new DocumentOutcome<bool>.Invalid(errors);
        }

        var contentType = input!.ContentType!;
        var contentId = input.ContentId;
        if (contentId is null || !await ExistsAsync(contentType, contentId, ct))
        {
            return Failed(ContentReportErrors.NotFound);
        }

        var now = clock.GetUtcNow();
        var dayStart = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);
        var lockKey = $"content-report:{db.RequireUserId()}";

        // The lock holds the daily limit for parallel requests of one user.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))", ct);
        var others = await db.ContentReports.CountAsync(
            row => row.CreatedAt >= dayStart && !(row.ContentType == contentType && row.ContentId == contentId), ct);
        if (others >= DailyLimit)
        {
            return Failed(ContentReportErrors.Limit);
        }

        var report = await db.ContentReports.SingleOrDefaultAsync(
            row => row.ContentType == contentType && row.ContentId == contentId, ct);
        if (report is null)
        {
            report = new ContentReport
            {
                Id = Guid.NewGuid(),
                ContentType = contentType,
                ContentId = contentId,
                Reason = input.Reason!,
            };
            db.ContentReports.Add(report);
        }

        report.Reason = input.Reason!;
        report.Note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();
        report.CreatedAt = now;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new DocumentOutcome<bool>.Ok(true);
    }

    private async Task<bool> ExistsAsync(string type, string id, CancellationToken ct)
    {
        var parts = id.Split(':', 2);
        return type switch
        {
            "prep_bank" => parts.Length == 2
                && (await prepBank.GetAsync(parts[0], ct))?.Items.Any(item => item.Id == parts[1]) == true,
            "interview_drill" => parts.Length == 2 && InterviewDrillCatalog.Find(parts[0], parts[1]) is not null,
            "coding_challenge" => CodingChallengeCatalog.Find(id) is not null,
            _ => (await glossary.ListAsync(ct)).Any(term => term.Id == id),
        };
    }

    private static DocumentOutcome<bool> Failed((int Status, string Code, string Detail) error) =>
        new DocumentOutcome<bool>.Failed(error.Status, error.Code, error.Detail);
}
