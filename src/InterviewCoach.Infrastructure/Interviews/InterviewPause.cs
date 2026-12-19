using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Interviews;

// The shared over-reservation pause: an active Interview pauses for budget and releases its reservation.
public static class InterviewPause
{
    public static async Task PauseForBudgetAsync(
        AppDbContext db,
        InterviewBudget budget,
        TimeProvider clock,
        Interview interview,
        CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var affected = await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE interviews
            SET status = 'paused', paused_reason = 'budget', last_seen_at = {now},
                last_checkpoint_at = {now}, updated_at = {now}
            WHERE id = {interview.Id} AND user_id = {db.RequireUserId()} AND status = 'active'
            """,
            ct);
        if (affected == 0)
        {
            await transaction.RollbackAsync(ct);
            await db.Entry(interview).ReloadAsync(ct);
            return;
        }

        await db.Entry(interview).ReloadAsync(ct);
        await budget.ReleaseAsync(interview, ct);
        await transaction.CommitAsync(ct);
    }
}
