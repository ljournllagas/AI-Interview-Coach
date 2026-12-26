using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.Progress;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Progress;

public sealed class ProgressActivityService(AppDbContext db, TimeProvider clock)
{
    public async Task<ProgressActivityView> ReadAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var (weekStart, weekEnd) = ProgressActivityRules.ManilaWeek(now);
        var counts = await CountAsync(weekStart.ToUniversalTime(), weekEnd.ToUniversalTime(), cancellationToken);
        var reviewCompletions = ReviewCompletionsQuery();

        var events = new List<ProgressActivityEventView>();

        var reviewRows = await reviewCompletions
            .OrderByDescending(row => row.CompletedAt)
            .ThenBy(row => row.Id)
            .Take(ProgressActivityRules.MaxTimelineItems)
            .Select(row => new { row.Id, row.CompletedAt })
            .ToListAsync(cancellationToken);
        events.AddRange(reviewRows.Select(row => Event(
            ProgressActivityRules.TypeReviewCompleted,
            row.Id,
            row.CompletedAt,
            ProgressActivityRules.ReviewHref())));

        var lessonRows = await db.StudyLessons
            .AsNoTracking()
            .Where(row => row.CompletedAt != null)
            .OrderByDescending(row => row.CompletedAt)
            .ThenBy(row => row.Id)
            .Take(ProgressActivityRules.MaxTimelineItems)
            .Select(row => new { row.Id, row.CompletedAt, row.StudyWorkspaceId })
            .ToListAsync(cancellationToken);
        events.AddRange(lessonRows.Select(row => Event(
            ProgressActivityRules.TypeLessonCompleted,
            row.Id,
            row.CompletedAt!.Value,
            ProgressActivityRules.LessonHref(row.StudyWorkspaceId, row.Id))));

        var quizRows = await (
                from attempt in db.StudyQuizAttempts.AsNoTracking()
                join lesson in db.StudyLessons.AsNoTracking()
                    on attempt.StudyLessonId equals lesson.Id
                orderby attempt.CreatedAt descending, attempt.Id
                select new
                {
                    attempt.Id,
                    attempt.CreatedAt,
                    lesson.StudyWorkspaceId,
                    LessonId = lesson.Id,
                })
            .Take(ProgressActivityRules.MaxTimelineItems)
            .ToListAsync(cancellationToken);
        events.AddRange(quizRows.Select(row => Event(
            ProgressActivityRules.TypeQuizAttempt,
            row.Id,
            row.CreatedAt,
            ProgressActivityRules.LessonHref(row.StudyWorkspaceId, row.LessonId))));

        var drillRows = await db.InterviewDrillProgress
            .AsNoTracking()
            .OrderByDescending(row => row.UpdatedAt)
            .ThenBy(row => row.Id)
            .Take(ProgressActivityRules.MaxTimelineItems)
            .Select(row => new { row.Id, row.UpdatedAt, row.ProfileKey, row.DrillId })
            .ToListAsync(cancellationToken);
        events.AddRange(drillRows.Select(row => Event(
            ProgressActivityRules.TypeDrillRated,
            row.Id,
            row.UpdatedAt,
            ProgressActivityRules.DrillHref(row.ProfileKey, row.DrillId))));

        var prepBankRows = await db.PrepBankProgress
            .AsNoTracking()
            .Where(row => row.RatedAt != null)
            .OrderByDescending(row => row.RatedAt)
            .ThenBy(row => row.Id)
            .Take(ProgressActivityRules.MaxTimelineItems)
            .Select(row => new
            {
                row.Id,
                row.RatedAt,
                row.ProfileKey,
                row.CompetencyKey,
                row.QuestionId,
            })
            .ToListAsync(cancellationToken);
        events.AddRange(prepBankRows.Select(row => Event(
            ProgressActivityRules.TypePrepBankRated,
            row.Id,
            row.RatedAt!.Value,
            ProgressActivityRules.PrepBankHref(row.ProfileKey, row.CompetencyKey, row.QuestionId))));

        var glossaryRows = await db.GlossaryTermProgresses
            .AsNoTracking()
            .Where(row => row.RatedAt != null)
            .OrderByDescending(row => row.RatedAt)
            .ThenBy(row => row.Id)
            .Take(ProgressActivityRules.MaxTimelineItems)
            .Select(row => new { row.Id, row.RatedAt, row.TermId })
            .ToListAsync(cancellationToken);
        events.AddRange(glossaryRows.Select(row => Event(
            ProgressActivityRules.TypeGlossaryRated,
            row.Id,
            row.RatedAt!.Value,
            ProgressActivityRules.GlossaryHref(row.TermId))));

        var codingRows = await db.CodingAttempts
            .AsNoTracking()
            .OrderByDescending(row => row.CreatedAt)
            .ThenBy(row => row.Id)
            .Take(ProgressActivityRules.MaxTimelineItems)
            .Select(row => new { row.Id, row.CreatedAt, row.ChallengeKey })
            .ToListAsync(cancellationToken);
        events.AddRange(codingRows.Select(row => Event(
            ProgressActivityRules.TypeCodingAttempt,
            row.Id,
            row.CreatedAt,
            ProgressActivityRules.CodingHref(row.ChallengeKey))));

        var practiceDrillRows = await db.PracticeDrills
            .AsNoTracking()
            .OrderByDescending(row => row.CreatedAt)
            .ThenBy(row => row.Id)
            .Take(ProgressActivityRules.MaxTimelineItems)
            .Select(row => new { row.Id, row.CreatedAt })
            .ToListAsync(cancellationToken);
        events.AddRange(practiceDrillRows.Select(row => Event(
            ProgressActivityRules.TypePracticeDrillStarted,
            row.Id,
            row.CreatedAt,
            ProgressActivityRules.PracticeDrillHref(row.Id))));

        var interviewRows = await db.Interviews
            .AsNoTracking()
            .Where(row => row.Status == InterviewStatuses.Ended && row.EndedAt != null)
            .OrderByDescending(row => row.EndedAt)
            .ThenBy(row => row.Id)
            .Take(ProgressActivityRules.MaxTimelineItems)
            .Select(row => new { row.Id, row.EndedAt })
            .ToListAsync(cancellationToken);
        events.AddRange(interviewRows.Select(row => Event(
            ProgressActivityRules.TypeInterviewEnded,
            row.Id,
            row.EndedAt!.Value,
            ProgressActivityRules.InterviewHref(row.Id))));

        var timeline = events
            .OrderByDescending(item => item.OccurredAt)
            .ThenBy(item => item.Type, StringComparer.Ordinal)
            .ThenBy(item => item.Id, StringComparer.Ordinal)
            .Take(ProgressActivityRules.MaxTimelineItems)
            .ToList();

        return new ProgressActivityView(
            weekStart,
            weekEnd,
            counts,
            timeline);
    }

    // The Learning Activity counts of [fromUtc, toUtc); the interview date plan reads past weeks with it.
    internal async Task<ProgressActivityCountsView> CountAsync(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken)
    {
        var reviewCompletions = ReviewCompletionsQuery();

        var reviews = await reviewCompletions
            .CountAsync(
                row => row.CompletedAt >= fromUtc && row.CompletedAt < toUtc,
                cancellationToken);
        var lessons = await db.StudyLessons
            .AsNoTracking()
            .CountAsync(
                row => row.CompletedAt != null
                    && row.CompletedAt >= fromUtc
                    && row.CompletedAt < toUtc,
                cancellationToken);
        var quizAttempts = await db.StudyQuizAttempts
            .AsNoTracking()
            .CountAsync(
                row => row.CreatedAt >= fromUtc && row.CreatedAt < toUtc,
                cancellationToken);
        var quizMisses = await db.StudyQuizAttempts
            .AsNoTracking()
            .CountAsync(
                row => row.CreatedAt >= fromUtc
                    && row.CreatedAt < toUtc
                    && row.CorrectCount < row.TotalCount,
                cancellationToken);
        var drillRatings = await db.InterviewDrillProgress
            .AsNoTracking()
            .CountAsync(
                row => row.UpdatedAt >= fromUtc && row.UpdatedAt < toUtc,
                cancellationToken);
        var prepBankRatings = await db.PrepBankProgress
            .AsNoTracking()
            .CountAsync(
                row => row.RatedAt != null
                    && row.RatedAt >= fromUtc
                    && row.RatedAt < toUtc,
                cancellationToken);
        var glossaryRatings = await db.GlossaryTermProgresses
            .AsNoTracking()
            .CountAsync(
                row => row.RatedAt != null
                    && row.RatedAt >= fromUtc
                    && row.RatedAt < toUtc,
                cancellationToken);
        var codingAttempts = await db.CodingAttempts
            .AsNoTracking()
            .CountAsync(
                row => row.CreatedAt >= fromUtc && row.CreatedAt < toUtc,
                cancellationToken);
        var practiceDrills = await db.PracticeDrills
            .AsNoTracking()
            .CountAsync(
                row => row.CreatedAt >= fromUtc && row.CreatedAt < toUtc,
                cancellationToken);
        var interviews = await db.Interviews
            .AsNoTracking()
            .CountAsync(
                row => row.Status == InterviewStatuses.Ended
                    && row.EndedAt != null
                    && row.EndedAt >= fromUtc
                    && row.EndedAt < toUtc,
                cancellationToken);

        var total = reviews
            + lessons
            + quizAttempts
            + drillRatings
            + prepBankRatings
            + glossaryRatings
            + practiceDrills
            + codingAttempts
            + interviews;

        return new ProgressActivityCountsView(
            reviews,
            lessons,
            quizAttempts,
            quizMisses,
            drillRatings,
            prepBankRatings,
            glossaryRatings,
            practiceDrills,
            codingAttempts,
            interviews,
            total);
    }

    // A Coding Lab rating writes its item's completion; the run already counts, so it is not a review (D-152).
    private IQueryable<ReviewCompletion> ReviewCompletionsQuery()
    {
        return db.ReviewCompletions
            .AsNoTracking()
            .Where(row => row.Source != ReviewQueueRules.SourceCodingAttempt
                || !db.CodingAttempts.Any(attempt => attempt.RatedAt == row.CompletedAt
                    && attempt.CareerProfileKey + ":" + attempt.ChallengeKey == row.ItemKey));
    }

    private static ProgressActivityEventView Event(
        string type,
        Guid rowId,
        DateTimeOffset occurredAt,
        string href) =>
        new(ProgressActivityRules.EventId(type, rowId), type, occurredAt, href);
}
