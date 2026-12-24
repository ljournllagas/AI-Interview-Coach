using System.Data.Common;
using InterviewCoach.Domain.Leaderboards;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace InterviewCoach.Infrastructure.Leaderboards;

public sealed class ScoreEventWriter(AppDbContext db, ILogger<ScoreEventWriter> logger)
{
    private const string Savepoint = "score_event";

    /// <summary>Held to the end of the transaction, so that a pass cannot earn while delete data runs (R11).</summary>
    public static Task LockAsync(AppDbContext db, Guid userId, CancellationToken ct)
    {
        var lockKey = $"signal-points:{userId}";
        return db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))", ct);
    }

    /// <summary>A failure here must not lose the record that earned the points (R10).</summary>
    public async Task TryRecordAsync(IDbContextTransaction transaction, ScoreEvent scoreEvent, CancellationToken ct)
    {
        scoreEvent.UserId = db.RequireUserId();
        await transaction.CreateSavepointAsync(Savepoint, ct);
        try
        {
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO score_events
                    (user_id, career_profile_key, source, source_key, interview_id, target_level, points, week_start, earned_at)
                VALUES
                    ({scoreEvent.UserId}, {scoreEvent.CareerProfileKey}, {scoreEvent.Source}, {scoreEvent.SourceKey},
                     {scoreEvent.InterviewId}, {scoreEvent.TargetLevel}, {scoreEvent.Points}, {scoreEvent.WeekStart}, {scoreEvent.EarnedAt})
                ON CONFLICT (user_id, career_profile_key, source, source_key) DO NOTHING
                """,
                ct);
        }
        catch (DbException error)
        {
            await transaction.RollbackToSavepointAsync(Savepoint, ct);
            // No content: the database message can quote row values.
            logger.LogError(
                "A {Source} score event was not saved ({SqlState}).", scoreEvent.Source, error.SqlState);
        }
    }
}
