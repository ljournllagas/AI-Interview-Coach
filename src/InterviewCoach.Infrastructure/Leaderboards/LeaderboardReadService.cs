using System.Data;
using System.Globalization;
using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Leaderboards;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Domain.Leaderboards;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Leaderboards;

/// <summary>
/// Reads that cross users. They read member rows, profile switches, selected Career Profiles, Score Events,
/// kudos, follows, blocks, received challenges and only the name a member chose to show. Each cross-user query names its filter.
/// </summary>
public sealed class LeaderboardReadService(AppDbContext db, TimeProvider clock)
{
    public const string MemberNotFound = "This member is not on the leaderboard. Reload the page.";

    public const string HiddenMember = "Hidden member";

    private const int ScoreEventsPerPage = 20;

    private sealed class BoardRow
    {
        public Guid UserId { get; set; }
        public Guid MemberId { get; set; }
        public string Name { get; set; } = "";
        public int Points { get; set; }
        public int AllTimePoints { get; set; }
        public DateTimeOffset? ReachedAt { get; set; }
        public bool Listed { get; set; }
        public int CodingPasses { get; set; }
        public int Interviews { get; set; }
    }

    /// <param name="window">week or all.</param>
    /// <param name="level">all, or one target level.</param>
    /// <param name="filter">all or following.</param>
    public async Task<DocumentOutcome<LeaderboardView>> BoardAsync(
        string profileKey, string window, string level, string filter, CancellationToken ct)
    {
        var viewerId = db.RequireUserId();
        var profile = await ActiveProfiles().SingleOrDefaultAsync(row => row.ProfileKey == profileKey, ct);
        if (profile is null)
        {
            return new DocumentOutcome<LeaderboardView>.Failed(
                404, "CAREER_PROFILE_NOT_FOUND", "This Career Profile does not exist. Reload the page.");
        }

        // One snapshot, so that a save or a deletion during the read cannot make the reads disagree.
        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var week = window == "week" ? LeaderboardRules.WeekStart(clock.GetUtcNow()) : (DateOnly?)null;
        var (_, ranked) = await RankAsync(profile, viewerId, week, level == "all" ? null : level, ct);
        var confirmed = await db.LeaderboardMembers.AnyAsync(row => row.UserId == viewerId && row.NoticeSeenAt != null, ct);
        var selected = await db.UserCareerProfiles
            .AnyAsync(row => row.UserId == viewerId && row.CareerProfileId == profile.Id, ct);
        var mine = confirmed && selected ? ranked.Single(row => row.Member.UserId == viewerId) : null;
        var blocked = await BlockedPairsAsync(viewerId, ct);
        var thisWeek = LeaderboardRules.WeekStart(clock.GetUtcNow());
        // shortcut: no index starts with (career_profile_key, week_start); add one when the board read slows.
        var kudos = await db.LeaderboardKudos.IgnoreQueryFilters()
            .Where(row => row.CareerProfileKey == profile.ProfileKey && row.WeekStart == thisWeek)
            .GroupBy(row => row.ReceiverUserId)
            .Select(rows => new { UserId = rows.Key, Count = rows.Count() })
            .ToDictionaryAsync(row => row.UserId, row => row.Count, ct);

        LeaderboardRowView Row(RankedMember row) => new(
            row.Rank,
            row.Member.MemberId,
            row.Member.Name,
            LeaderboardRules.Tier(row.Member.AllTimePoints),
            row.Member.Points,
            row.Member.UserId == viewerId,
            kudos.GetValueOrDefault(row.Member.UserId));

        // Ranks are set before blocked members leave, so a row keeps its board rank (R19).
        var listed = ranked
            .Where(row => row.Member.Listed && row.Member.Points > 0 && !blocked.Contains(row.Member.UserId))
            .ToList();
        IEnumerable<RankedMember> rows = listed.Take(LeaderboardRules.BoardSize);
        if (filter == "following")
        {
            var followed = await db.LeaderboardFollows.Select(row => row.FollowedUserId).ToListAsync(ct);
            rows = listed.Where(row => row.Member.UserId == viewerId || followed.Contains(row.Member.UserId));
        }

        LeaderboardViewerView? viewer = null;
        if (mine is not null)
        {
            var above = mine.Member.Points > 0
                ? listed.LastOrDefault(row => row.Member.Points > mine.Member.Points)
                : null;
            viewer = new LeaderboardViewerView(
                Row(mine),
                !mine.Member.Listed,
                above is null
                    ? null
                    : new LeaderboardNextAbove(above.Member.Points - mine.Member.Points, above.Member.Name),
                await db.RivalChallenges.IgnoreQueryFilters().CountAsync(row => row.ReceiverUserId == viewerId
                    && row.Status == "open" && row.ExpiresAt > clock.GetUtcNow(), ct));
        }

        var state = !confirmed ? "no_member"
            : !selected ? "not_selected"
            : mine!.Member.Listed ? "listed" : "hidden";
        return new DocumentOutcome<LeaderboardView>.Ok(new LeaderboardView(
            profile.ProfileKey,
            profile.DisplayName,
            window,
            level,
            rows.Select(Row).ToList(),
            viewer,
            state));
    }

    public async Task<DocumentOutcome<MemberCardView>> CardAsync(Guid publicId, CancellationToken ct)
    {
        var viewerId = db.RequireUserId();
        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var member = await db.LeaderboardMembers.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(row => row.PublicId == publicId, ct);
        var own = member?.UserId == viewerId;
        var profiles = member is null ? [] : await ProfilesOfAsync(member, own, ct);
        if (member is null
            || (!own && (profiles.Count == 0 || (await BlockedPairsAsync(viewerId, ct)).Contains(member.UserId))))
        {
            return new DocumentOutcome<MemberCardView>.Failed(
                404, "MEMBER_NOT_FOUND", MemberNotFound);
        }

        var thisWeek = LeaderboardRules.WeekStart(clock.GetUtcNow());
        var kudos = await db.LeaderboardKudos.IgnoreQueryFilters()
            .Where(row => row.ReceiverUserId == member.UserId && row.WeekStart == thisWeek)
            .Select(row => new { row.CareerProfileKey, row.UserId })
            .ToListAsync(ct);
        var following = await db.LeaderboardFollows.AnyAsync(row => row.FollowedUserId == member.UserId, ct);
        var passed = own ? [] : await db.ScoreEvents
            .Where(row => row.Source == ScoreSources.CodingPass)
            .Select(row => row.SourceKey)
            .ToListAsync(ct);
        var challenged = own ? [] : await db.RivalChallenges
            .Where(row => row.ReceiverUserId == member.UserId)
            .Select(row => row.ChallengeKey)
            .ToListAsync(ct);
        var cards = new List<MemberCardProfile>(profiles.Count);
        foreach (var profile in profiles)
        {
            var (row, all) = await CardRowAsync(profile, member.UserId, null, ct);
            var (_, week) = await CardRowAsync(profile, member.UserId, thisWeek, ct);
            var next = own ? LeaderboardRules.NextTier(row.AllTimePoints) : null;
            cards.Add(new MemberCardProfile(
                profile.ProfileKey,
                profile.DisplayName,
                LeaderboardRules.Tier(row.AllTimePoints),
                next?.Name,
                next?.PointsNeeded,
                row.CodingPasses,
                row.Interviews,
                week,
                all,
                kudos.Count(row => row.CareerProfileKey == profile.ProfileKey),
                kudos.Any(row => row.CareerProfileKey == profile.ProfileKey && row.UserId == viewerId),
                CodingChallengeCatalog.Challenges
                    .Where(challenge => challenge.CareerProfileKey == profile.ProfileKey
                        && passed.Contains(challenge.Key) && !challenged.Contains(challenge.Key))
                    .Select(challenge => new ChallengeOption(challenge.Key, challenge.Title))
                    .ToList()));
        }

        if (await ShownNameAsync(member, ct) is not { } name)
        {
            return new DocumentOutcome<MemberCardView>.Failed(404, "MEMBER_NOT_FOUND", MemberNotFound);
        }

        return new DocumentOutcome<MemberCardView>.Ok(new MemberCardView(
            member.PublicId,
            name,
            member.CreatedAt.ToOffset(ProgressActivityRules.ManilaOffset).ToString("yyyy-MM", CultureInfo.InvariantCulture),
            own,
            cards,
            following));
    }

    /// <summary>
    /// The active Selected Career Profiles that show the member to others. The owner gets each of them.
    /// </summary>
    public async Task<List<CareerProfile>> ProfilesOfAsync(LeaderboardMember member, bool own, CancellationToken ct)
    {
        if (!own && (member.NoticeSeenAt is null || !member.Visible))
        {
            return [];
        }

        return await (
            from selection in db.UserCareerProfiles.IgnoreQueryFilters()
            join profile in ActiveProfiles() on selection.CareerProfileId equals profile.Id
            where selection.UserId == member.UserId
                && (own || !db.LeaderboardProfileVisibility.IgnoreQueryFilters().Any(row =>
                    row.UserId == member.UserId && row.CareerProfileKey == profile.ProfileKey && !row.Visible))
            orderby profile.DisplayName, profile.ProfileKey
            select profile).ToListAsync(ct);
    }

    public async Task<bool> ShowsOnAsync(LeaderboardMember member, string? profileKey, CancellationToken ct) =>
        (await ProfilesOfAsync(member, own: false, ct)).Any(profile => profile.ProfileKey == profileKey);

    /// <summary>The Leaderboard Name of the member, or null when the account is gone.</summary>
    public async Task<string?> ShownNameAsync(LeaderboardMember member, CancellationToken ct)
    {
        // Only the column that the member chose to show is read.
        var chosen = await db.Users.AsNoTracking()
            .Where(user => user.Id == member.UserId)
            .Select(user => new
            {
                Google = member.NameOption == "google_name" ? user.GoogleName : null,
                Email = member.NameOption == "email" ? user.Email : null,
            })
            .SingleOrDefaultAsync(ct);
        return chosen is null
            ? null
            : LeaderboardNameRules.DisplayName(
                member.NameOption, member.GeneratedName, member.Nickname, chosen.Google, chosen.Email ?? string.Empty);
    }

    /// <summary>The users that <paramref name="userId"/> blocked, and the users who blocked them.</summary>
    public async Task<HashSet<Guid>> BlockedPairsAsync(Guid userId, CancellationToken ct) =>
        [.. await db.LeaderboardBlocks.IgnoreQueryFilters()
            .Where(row => row.UserId == userId || row.BlockedUserId == userId)
            .Select(row => row.UserId == userId ? row.BlockedUserId : row.UserId)
            .ToListAsync(ct)];

    /// <summary>
    /// The member id and name of other users. A member that no profile shows is "Hidden member".
    /// A user without a member row has no entry.
    /// </summary>
    public async Task<Dictionary<Guid, MemberRef>> OtherMembersAsync(
        IReadOnlyCollection<Guid> userIds, CancellationToken ct)
    {
        var rows = await (
            from member in db.LeaderboardMembers.IgnoreQueryFilters().AsNoTracking()
            join user in db.Users on member.UserId equals user.Id
            where userIds.Contains(member.UserId)
            select new
            {
                Member = member,
                Google = member.NameOption == "google_name" ? user.GoogleName : null,
                Email = member.NameOption == "email" ? user.Email : null,
                // The rule of ProfilesOfAsync for another viewer.
                Shown = member.NoticeSeenAt != null && member.Visible && (
                    from selection in db.UserCareerProfiles
                    join profile in ActiveProfiles() on selection.CareerProfileId equals profile.Id
                    where selection.UserId == member.UserId
                        && !db.LeaderboardProfileVisibility.Any(row => row.UserId == member.UserId
                            && row.CareerProfileKey == profile.ProfileKey && !row.Visible)
                    select profile).Any(),
            }).ToListAsync(ct);

        return rows.ToDictionary(
            row => row.Member.UserId,
            row => new MemberRef(
                row.Member.PublicId,
                row.Shown
                    ? LeaderboardNameRules.DisplayName(row.Member.NameOption, row.Member.GeneratedName,
                        row.Member.Nickname, row.Google, row.Email ?? string.Empty)
                    : HiddenMember));
    }

    public async Task<DocumentOutcome<ScoreEventPage>> ScoreEventsAsync(string? cursor, CancellationToken ct)
    {
        (DateTimeOffset EarnedAt, Guid Id)? after = null;
        if (cursor is not null)
        {
            var parts = cursor.Split('_');
            if (parts.Length != 2
                || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
                || ticks > DateTime.MaxValue.Ticks
                || !Guid.TryParseExact(parts[1], "N", out var id))
            {
                return new DocumentOutcome<ScoreEventPage>.Failed(
                    400, "INVALID_CURSOR", "The list position is not valid. Reload the page.");
            }

            after = (new DateTimeOffset(ticks, TimeSpan.Zero), id);
        }

        // shortcut: loads every Score Event of the user to mark the counted ones; page in SQL when a user has thousands.
        var events = await db.ScoreEvents.AsNoTracking().ToListAsync(ct);
        var counted = events
            .GroupBy(row => row.CareerProfileKey)
            .SelectMany(group => LeaderboardRules.CountedIds(group
                .Select(row => new ScoreFact(
                    row.Id, row.Source, row.TargetLevel, row.Points, row.WeekStart, row.EarnedAt))
                .ToList()))
            .ToHashSet();
        var names = await db.CareerProfiles.AsNoTracking()
            .ToDictionaryAsync(profile => profile.ProfileKey, profile => profile.DisplayName, ct);
        var page = events
            .OrderByDescending(row => row.EarnedAt)
            .ThenByDescending(row => row.Id)
            .Where(row => after is not { } last
                || row.EarnedAt < last.EarnedAt
                || (row.EarnedAt == last.EarnedAt && row.Id.CompareTo(last.Id) < 0))
            .Take(ScoreEventsPerPage + 1)
            .ToList();
        var items = page.Take(ScoreEventsPerPage)
            .Select(row => new ScoreEventItem(
                row.Id,
                row.Source,
                row.CareerProfileKey,
                names.GetValueOrDefault(row.CareerProfileKey, row.CareerProfileKey),
                row.Points,
                counted.Contains(row.Id),
                row.EarnedAt))
            .ToList();
        var next = page.Count > ScoreEventsPerPage
            ? string.Create(CultureInfo.InvariantCulture, $"{items[^1].EarnedAt.UtcTicks}_{items[^1].Id:N}")
            : null;
        return new DocumentOutcome<ScoreEventPage>.Ok(new ScoreEventPage(items, next));
    }

    private IQueryable<CareerProfile> ActiveProfiles() =>
        db.CareerProfiles.AsNoTracking()
            .Where(profile => profile.LifecycleStatus == "active" && profile.CurrentVersionNumber != null);

    private async Task<(BoardRow Row, MemberCardWindow Window)> CardRowAsync(
        CareerProfile profile, Guid userId, DateOnly? week, CancellationToken ct)
    {
        var (rows, ranked) = await RankAsync(profile, userId, week, null, ct);
        var mine = ranked.Single(row => row.Member.UserId == userId);
        return (rows.Single(row => row.UserId == userId), new MemberCardWindow(mine.Member.Points, mine.Rank));
    }

    /// <summary>One row per listed member with a counted event, plus the viewer's own member row, ranked.</summary>
    private async Task<(List<BoardRow> Rows, IReadOnlyList<RankedMember> Ranked)> RankAsync(
        CareerProfile profile, Guid viewerId, DateOnly? week, string? level, CancellationToken ct)
    {
        // The counted rule is the one of LeaderboardRules.CountedIds.
        var rows = await db.Database.SqlQuery<BoardRow>($"""
            WITH listed AS (
              SELECT m.user_id FROM leaderboard_members m
              JOIN user_career_profiles s ON s.user_id = m.user_id AND s.career_profile_id = {profile.Id}
              LEFT JOIN leaderboard_profile_visibility v
                ON v.user_id = m.user_id AND v.career_profile_key = {profile.ProfileKey}
              WHERE m.notice_seen_at IS NOT NULL AND m.visible AND COALESCE(v.visible, TRUE)
            ),
            counted AS (
              SELECT user_id, source, points, week_start, earned_at, target_level FROM (
                SELECT e.*, row_number() OVER (
                  PARTITION BY e.user_id, e.source, e.week_start
                  ORDER BY CASE WHEN e.source = 'interview_report' THEN e.points END DESC, e.earned_at, e.id) AS n
                FROM score_events e
                WHERE e.career_profile_key = {profile.ProfileKey}
                  AND (e.user_id = {viewerId} OR e.user_id IN (SELECT user_id FROM listed))
              ) ranked
              WHERE source NOT IN ('interview_report', 'rival_bonus') OR n <= 3
            ),
            totals AS (
              SELECT user_id,
                COALESCE(SUM(points) FILTER (WHERE ({week}::date IS NULL OR week_start = {week}::date)
                  AND ({level}::text IS NULL OR target_level = {level}::text)), 0)::int AS points,
                MAX(earned_at) FILTER (WHERE ({week}::date IS NULL OR week_start = {week}::date)
                  AND ({level}::text IS NULL OR target_level = {level}::text)) AS reached_at,
                SUM(points)::int AS all_time_points,
                (COUNT(*) FILTER (WHERE source = 'coding_pass'))::int AS coding_passes,
                (COUNT(*) FILTER (WHERE source = 'interview_report'))::int AS interviews
              FROM counted GROUP BY user_id
            )
            SELECT m.user_id AS user_id, m.public_id AS member_id,
              COALESCE(NULLIF(CASE m.name_option
                WHEN 'nickname' THEN m.nickname
                WHEN 'google_name' THEN u.google_name
                WHEN 'email' THEN u.email
              END, ''), m.generated_name) AS name,
              COALESCE(t.points, 0) AS points,
              COALESCE(t.all_time_points, 0) AS all_time_points,
              t.reached_at AS reached_at,
              (l.user_id IS NOT NULL) AS listed,
              COALESCE(t.coding_passes, 0) AS coding_passes,
              COALESCE(t.interviews, 0) AS interviews
            FROM leaderboard_members m
            JOIN users u ON u.id = m.user_id
            LEFT JOIN totals t ON t.user_id = m.user_id
            LEFT JOIN listed l ON l.user_id = m.user_id
            WHERE m.user_id = {viewerId} OR (l.user_id IS NOT NULL AND t.user_id IS NOT NULL)
            """).ToListAsync(ct);

        return (rows, LeaderboardRules.Rank(rows.Select(row => new MemberScore(
            row.UserId, row.MemberId, row.Name, row.Points, row.AllTimePoints, row.ReachedAt, row.Listed))));
    }
}
