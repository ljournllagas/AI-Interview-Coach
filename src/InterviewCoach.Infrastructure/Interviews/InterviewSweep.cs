using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Interviews;

// Lazy, server-authoritative transitions (R6); there are no timers.
public sealed class InterviewSweep(AppDbContext db, InterviewBudget budget, TimeProvider clock)
{
    private static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan ExpireAfter = TimeSpan.FromDays(7);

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
        interview.Status = InterviewStatuses.Interrupted;
        interview.UpdatedAt = now;
        await budget.ReleaseAsync(interview, ct);
        await db.SaveChangesAsync(ct);
    }

    private async Task ExpireAsync(Interview interview, DateTimeOffset now, CancellationToken ct)
    {
        interview.Status = InterviewStatuses.Expired;
        interview.ExpiredAt = now;
        interview.UpdatedAt = now;
        await budget.ReleaseAsync(interview, ct);
        await db.SaveChangesAsync(ct);
    }

    private static bool IsStale(Interview interview, DateTimeOffset now) =>
        interview.LastSeenAt is not { } lastSeen || now - lastSeen > StaleAfter;
}
