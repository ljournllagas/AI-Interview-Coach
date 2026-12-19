using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Interviews;

// Lazy, server-authoritative transitions (R6); there are no timers.
public sealed class InterviewSweep(AppDbContext db, InterviewBudget budget, TimeProvider clock)
{
    private static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan ExpireAfter = InterviewViews.ResumeWindow;

    private static readonly string[] OpenStatuses =
        [InterviewStatuses.Ready, InterviewStatuses.Active, InterviewStatuses.Paused, InterviewStatuses.Interrupted];

    public async Task RunAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var open = await db.Interviews
            .Where(interview => OpenStatuses.Contains(interview.Status))
            .ToListAsync(ct);

        foreach (var interview in open)
        {
            if (interview.Status == InterviewStatuses.Active && IsStale(interview, now))
            {
                await InterruptAsync(interview, now, ct);
            }

            if (interview.Status != InterviewStatuses.Active
                && now - interview.LastCheckpointAt > ExpireAfter)
            {
                await ExpireAsync(interview, now, ct);
            }
        }
    }

    public async Task<Interview?> RunStaleOnlyAsync(Guid interviewId, CancellationToken ct)
    {
        var interview = await db.Interviews.FirstOrDefaultAsync(row => row.Id == interviewId, ct);
        if (interview is { Status: InterviewStatuses.Active })
        {
            var now = clock.GetUtcNow();
            if (IsStale(interview, now))
            {
                await InterruptAsync(interview, now, ct);
            }
        }

        return interview;
    }

    private async Task InterruptAsync(Interview interview, DateTimeOffset now, CancellationToken ct)
    {
        // Only the request whose conditional update flips the status it read interrupts and releases.
        var affected = await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE interviews SET status = 'interrupted', updated_at = {now}
            WHERE id = {interview.Id} AND user_id = {db.RequireUserId()} AND status = 'active'
            """,
            ct);
        await db.Entry(interview).ReloadAsync(ct);
        if (affected > 0)
        {
            await budget.ReleaseAsync(interview, ct);
        }
    }

    private async Task ExpireAsync(Interview interview, DateTimeOffset now, CancellationToken ct)
    {
        var affected = await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE interviews SET status = 'expired', expired_at = {now}, updated_at = {now}
            WHERE id = {interview.Id} AND user_id = {db.RequireUserId()} AND status = {interview.Status}
            """,
            ct);
        await db.Entry(interview).ReloadAsync(ct);
        if (affected > 0)
        {
            await budget.ReleaseAsync(interview, ct);
        }
    }

    private static bool IsStale(Interview interview, DateTimeOffset now) =>
        interview.LastSeenAt is not { } lastSeen || now - lastSeen > StaleAfter;
}
