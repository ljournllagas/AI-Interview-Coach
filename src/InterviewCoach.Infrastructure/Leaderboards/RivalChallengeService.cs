using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Leaderboards;
using InterviewCoach.Domain.Leaderboards;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Leaderboards;

/// <summary>
/// Rival Challenges. A query that ignores the owner filter must name the user ids itself.
/// </summary>
public sealed class RivalChallengeService(AppDbContext db, LeaderboardReadService reads, TimeProvider clock)
{
    public async Task<RivalChallengesView> ListAsync(CancellationToken ct)
    {
        var userId = db.RequireUserId();
        var now = clock.GetUtcNow();
        var rows = await db.RivalChallenges.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.UserId == userId || row.ReceiverUserId == userId)
            .OrderByDescending(row => row.CreatedAt)
            .ToListAsync(ct);
        var others = await reads.OtherMembersAsync(
            rows.Select(row => row.UserId == userId ? row.ReceiverUserId : row.UserId).Distinct().ToList(), ct);
        var blocked = await reads.BlockedPairsAsync(userId, ct);
        var profiles = await db.CareerProfiles.AsNoTracking()
            .ToDictionaryAsync(profile => profile.ProfileKey, profile => profile.DisplayName, ct);
        var passed = await db.ScoreEvents
            .Where(row => row.Source == ScoreSources.CodingPass)
            .Select(row => row.SourceKey)
            .ToListAsync(ct);
        var opened = await db.CodingSolutionOpens.Select(row => row.ChallengeKey).ToListAsync(ct);

        string Name(Guid id) => !blocked.Contains(id) && others.TryGetValue(id, out var member)
            ? member.Name
            : LeaderboardReadService.HiddenMember;
        string Profile(string key) => profiles.GetValueOrDefault(key, key);
        static string Title(string key) => CodingChallengeCatalog.Find(key)?.Challenge.Title ?? key;
        string Status(RivalChallenge row) => StatusAt(row, now);

        return new RivalChallengesView(
            rows.Where(row => row.ReceiverUserId == userId && Status(row) == "open")
                .Select(row => new ReceivedChallenge(
                    row.Id,
                    Name(row.UserId),
                    Profile(row.CareerProfileKey),
                    row.ChallengeKey,
                    Title(row.ChallengeKey),
                    row.ExpiresAt,
                    passed.Contains(row.ChallengeKey) ? "already_passed"
                        : opened.Contains(row.ChallengeKey) ? "solution_opened"
                        : null))
                .ToList(),
            rows.Where(row => row.UserId == userId)
                .Select(row => new SentChallenge(
                    row.Id,
                    Name(row.ReceiverUserId),
                    Profile(row.CareerProfileKey),
                    Title(row.ChallengeKey),
                    Status(row),
                    row.ExpiresAt))
                .ToList());
    }

    /// <summary>No job writes "expired": an open challenge past its time reads as expired (R39).</summary>
    internal static string StatusAt(RivalChallenge row, DateTimeOffset now) =>
        row.Status == "open" && row.ExpiresAt <= now ? "expired" : row.Status;

    /// <summary>Never reads what the receiver passed or opened, so the answer cannot tell it.</summary>
    public async Task<DocumentOutcome<bool>> SendAsync(RivalChallengeInput input, CancellationToken ct)
    {
        var userId = db.RequireUserId();
        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var member = await SocialLocks.LockPairAsync(db, input.MemberId, ct);
        if (member is null)
        {
            return NotFound();
        }

        if (member.UserId == userId)
        {
            return Failed(400, "CANNOT_TARGET_SELF", "You cannot do this to yourself.");
        }

        if ((await reads.BlockedPairsAsync(userId, ct)).Contains(member.UserId)
            || !await reads.ShowsOnAsync(member, input.ProfileKey, ct))
        {
            return NotFound();
        }

        var mine = await db.LeaderboardMembers.AsNoTracking().SingleOrDefaultAsync(ct);
        if (mine is null || !await reads.ShowsOnAsync(mine, input.ProfileKey, ct))
        {
            return Failed(409, "SENDER_NOT_VISIBLE",
                "Show yourself on this leaderboard to send kudos and challenges.");
        }

        var challenge = CodingChallengeCatalog.Find(input.ChallengeKey ?? string.Empty)?.Challenge;
        if (challenge is null
            || challenge.CareerProfileKey != input.ProfileKey
            || !await db.ScoreEvents.AnyAsync(
                row => row.Source == ScoreSources.CodingPass && row.SourceKey == challenge.Key, ct))
        {
            return Failed(400, "CHALLENGE_NOT_PASSED", "Pass this challenge before you send it.");
        }

        if (await db.RivalChallenges.AnyAsync(
                row => row.ReceiverUserId == member.UserId && row.ChallengeKey == challenge.Key, ct))
        {
            return Failed(409, "CHALLENGE_ALREADY_SENT", "You already sent this member this challenge.");
        }

        if (await db.RivalChallenges.CountAsync(row => row.Status == "open" && row.ExpiresAt > now, ct)
            >= LeaderboardRules.MaxOpenChallenges)
        {
            return Failed(409, "CHALLENGE_LIMIT", "You have 5 open challenges. Wait for one to end.");
        }

        db.RivalChallenges.Add(new RivalChallenge
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ReceiverUserId = member.UserId,
            CareerProfileKey = challenge.CareerProfileKey,
            ChallengeKey = challenge.Key,
            Status = "open",
            CreatedAt = now,
            ExpiresAt = now + LeaderboardRules.ChallengeLifetime,
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new DocumentOutcome<bool>.Ok(true);
    }

    public async Task<DocumentOutcome<bool>> DeclineAsync(Guid id, CancellationToken ct)
    {
        var userId = db.RequireUserId();
        var now = clock.GetUtcNow();
        var declined = await db.RivalChallenges.IgnoreQueryFilters()
            .Where(row => row.Id == id && row.ReceiverUserId == userId && row.Status == "open" && row.ExpiresAt > now)
            .ExecuteUpdateAsync(set => set
                .SetProperty(row => row.Status, "declined")
                .SetProperty(row => row.ResolvedAt, now), ct);
        return declined == 0
            ? Failed(404, "CHALLENGE_NOT_FOUND", "This challenge is not open. Reload the page.")
            : new DocumentOutcome<bool>.Ok(true);
    }

    /// <summary>
    /// Expires each open challenge, sent or received, whose profile no longer shows <paramref name="userId"/>.
    /// Call it in the transaction that holds the user's social lock.
    /// </summary>
    internal static Task ExpireHiddenAsync(AppDbContext db, Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        // The rule of LeaderboardReadService.ProfilesOfAsync for another viewer.
        var shown =
            from member in db.LeaderboardMembers
            join selection in db.UserCareerProfiles on member.UserId equals selection.UserId
            join profile in db.CareerProfiles on selection.CareerProfileId equals profile.Id
            where member.UserId == userId && member.NoticeSeenAt != null && member.Visible
                && profile.LifecycleStatus == "active" && profile.CurrentVersionNumber != null
                && !db.LeaderboardProfileVisibility.Any(row =>
                    row.UserId == userId && row.CareerProfileKey == profile.ProfileKey && !row.Visible)
            select profile.ProfileKey;

        return db.RivalChallenges.IgnoreQueryFilters()
            .Where(row => row.Status == "open"
                && (row.UserId == userId || row.ReceiverUserId == userId)
                && !shown.Contains(row.CareerProfileKey))
            .ExecuteUpdateAsync(set => set
                .SetProperty(row => row.Status, "expired")
                .SetProperty(row => row.ResolvedAt, now), ct);
    }

    private static DocumentOutcome<bool> NotFound() =>
        Failed(404, "MEMBER_NOT_FOUND", LeaderboardReadService.MemberNotFound);

    private static DocumentOutcome<bool> Failed(int status, string code, string detail) =>
        new DocumentOutcome<bool>.Failed(status, code, detail);
}
