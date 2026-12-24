using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Leaderboards;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.Leaderboards;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Leaderboards;

/// <summary>
/// Follows, blocks and kudos. A query that ignores the owner filter must name the user ids itself.
/// </summary>
public sealed class SocialService(AppDbContext db, LeaderboardReadService reads, TimeProvider clock)
{
    public async Task<DocumentOutcome<bool>> FollowAsync(Guid publicId, CancellationToken ct)
    {
        var userId = db.RequireUserId();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var member = await SocialLocks.LockPairAsync(db, publicId, ct);
        if (member?.UserId == userId)
        {
            return Self();
        }

        if (member is null
            || (await reads.BlockedPairsAsync(userId, ct)).Contains(member.UserId)
            || (await reads.ProfilesOfAsync(member, own: false, ct)).Count == 0)
        {
            return NotFound();
        }

        var followed = await db.LeaderboardFollows.AsNoTracking().Select(row => row.FollowedUserId).ToListAsync(ct);
        if (!followed.Contains(member.UserId))
        {
            if (followed.Count >= LeaderboardRules.MaxFollows)
            {
                return Failed(409, "FOLLOW_LIMIT", "You follow 100 members. Unfollow a member to follow another.");
            }

            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO leaderboard_follows (follower_user_id, followed_user_id, created_at)
                VALUES ({userId}, {member.UserId}, {clock.GetUtcNow()})
                """, ct);
            await transaction.CommitAsync(ct);
        }

        return new DocumentOutcome<bool>.Ok(true);
    }

    public async Task UnfollowAsync(Guid publicId, CancellationToken ct)
    {
        if (await UserIdOfAsync(publicId, ct) is { } otherId)
        {
            await db.LeaderboardFollows.Where(row => row.FollowedUserId == otherId).ExecuteDeleteAsync(ct);
        }
    }

    public async Task<DocumentOutcome<bool>> BlockAsync(Guid publicId, CancellationToken ct)
    {
        var userId = db.RequireUserId();
        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var member = await SocialLocks.LockPairAsync(db, publicId, ct);
        if (member?.UserId == userId)
        {
            return Self();
        }

        if (member is null)
        {
            return NotFound();
        }

        var otherId = member.UserId;
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO leaderboard_blocks (blocker_user_id, blocked_user_id, created_at)
            VALUES ({userId}, {otherId}, {now})
            ON CONFLICT DO NOTHING
            """, ct);
        await db.LeaderboardFollows.IgnoreQueryFilters()
            .Where(row => (row.UserId == userId && row.FollowedUserId == otherId)
                || (row.UserId == otherId && row.FollowedUserId == userId))
            .ExecuteDeleteAsync(ct);
        await db.RivalChallenges.IgnoreQueryFilters()
            .Where(row => row.Status == "open"
                && ((row.UserId == userId && row.ReceiverUserId == otherId)
                    || (row.UserId == otherId && row.ReceiverUserId == userId)))
            .ExecuteUpdateAsync(set => set
                .SetProperty(row => row.Status, "expired")
                .SetProperty(row => row.ResolvedAt, now), ct);
        await transaction.CommitAsync(ct);
        return new DocumentOutcome<bool>.Ok(true);
    }

    public async Task UnblockAsync(Guid publicId, CancellationToken ct)
    {
        if (await UserIdOfAsync(publicId, ct) is { } otherId)
        {
            await db.LeaderboardBlocks.Where(row => row.BlockedUserId == otherId).ExecuteDeleteAsync(ct);
        }
    }

    public async Task<DocumentOutcome<bool>> SendKudosAsync(Guid publicId, string profileKey, CancellationToken ct)
    {
        var userId = db.RequireUserId();
        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var member = await SocialLocks.LockPairAsync(db, publicId, ct);
        if (member is null)
        {
            return NotFound();
        }

        if (member.UserId == userId)
        {
            return Self();
        }

        if ((await reads.BlockedPairsAsync(userId, ct)).Contains(member.UserId)
            || !await IsVisibleOnAsync(member, profileKey, ct))
        {
            return NotFound();
        }

        var mine = await db.LeaderboardMembers.AsNoTracking().SingleOrDefaultAsync(ct);
        if (mine is null || !await IsVisibleOnAsync(mine, profileKey, ct))
        {
            return Failed(409, "SENDER_NOT_VISIBLE",
                "Show yourself on this leaderboard to send kudos and challenges.");
        }

        var week = LeaderboardRules.WeekStart(now);
        var sent = await db.LeaderboardKudos.AnyAsync(row => row.ReceiverUserId == member.UserId
            && row.CareerProfileKey == profileKey && row.WeekStart == week, ct);
        if (!sent)
        {
            var midnight = new DateTimeOffset(
                now.ToOffset(ProgressActivityRules.ManilaOffset).Date,
                ProgressActivityRules.ManilaOffset).ToUniversalTime();
            if (await db.LeaderboardKudos.CountAsync(row => row.CreatedAt >= midnight, ct)
                >= LeaderboardRules.KudosPerDay)
            {
                return Failed(429, "KUDOS_LIMIT", "You sent 30 kudos today. Try again tomorrow.");
            }

            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO leaderboard_kudos
                  (giver_user_id, receiver_user_id, career_profile_key, week_start, created_at)
                VALUES ({userId}, {member.UserId}, {profileKey}, {week}, {now})
                """, ct);
            await transaction.CommitAsync(ct);
        }

        return new DocumentOutcome<bool>.Ok(true);
    }

    /// <summary>Removes the caller's kudos of this week. A removed kudos no longer counts for today.</summary>
    public async Task TakeBackKudosAsync(Guid publicId, string profileKey, CancellationToken ct)
    {
        if (await UserIdOfAsync(publicId, ct) is { } otherId)
        {
            var week = LeaderboardRules.WeekStart(clock.GetUtcNow());
            await db.LeaderboardKudos
                .Where(row => row.ReceiverUserId == otherId
                    && row.CareerProfileKey == profileKey && row.WeekStart == week)
                .ExecuteDeleteAsync(ct);
        }
    }

    private async Task<bool> IsVisibleOnAsync(LeaderboardMember member, string profileKey, CancellationToken ct) =>
        (await reads.ProfilesOfAsync(member, own: false, ct)).Any(profile => profile.ProfileKey == profileKey);

    private Task<Guid?> UserIdOfAsync(Guid publicId, CancellationToken ct) =>
        db.LeaderboardMembers.IgnoreQueryFilters()
            .Where(row => row.PublicId == publicId)
            .Select(row => (Guid?)row.UserId)
            .SingleOrDefaultAsync(ct);

    private static DocumentOutcome<bool> Self() =>
        Failed(400, "CANNOT_TARGET_SELF", "You cannot do this to yourself.");

    private static DocumentOutcome<bool> NotFound() =>
        Failed(404, "MEMBER_NOT_FOUND", LeaderboardReadService.MemberNotFound);

    private static DocumentOutcome<bool> Failed(int status, string code, string detail) =>
        new DocumentOutcome<bool>.Failed(status, code, detail);
}
