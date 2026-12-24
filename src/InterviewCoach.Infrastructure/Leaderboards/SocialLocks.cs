using InterviewCoach.Domain.Leaderboards;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Leaderboards;

/// <summary>
/// Serializes social writes. Lock order: signal-points, leaderboard-member, social in ascending user id order,
/// users rows, other rows.
/// </summary>
internal static class SocialLocks
{
    public static Task LockAsync(AppDbContext db, Guid userId, CancellationToken ct)
    {
        var lockKey = $"social:{userId}";
        return db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))", ct);
    }

    /// <summary>Locks the signed-in user and the member of <paramref name="publicId"/>. Null when there is no member.</summary>
    public static async Task<LeaderboardMember?> LockPairAsync(AppDbContext db, Guid publicId, CancellationToken ct)
    {
        var userId = db.RequireUserId();
        var members = db.LeaderboardMembers.IgnoreQueryFilters().AsNoTracking().Where(row => row.PublicId == publicId);
        if (await members.Select(row => (Guid?)row.UserId).SingleOrDefaultAsync(ct) is not { } otherId)
        {
            return null;
        }

        foreach (var id in new[] { userId, otherId }.Distinct().Order())
        {
            await LockAsync(db, id, ct);
        }

        await db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM users WHERE id IN ({userId}, {otherId}) ORDER BY id FOR KEY SHARE", ct);
        return await members.SingleOrDefaultAsync(ct);
    }
}
