using InterviewCoach.Application.Progress;

namespace InterviewCoach.Application.Leaderboards;

public static class ScoreSources
{
    public const string CodingPass = "coding_pass";

    public const string InterviewReport = "interview_report";

    public const string RivalBonus = "rival_bonus";
}

/// <summary>One Score Event of one user on one Career Profile.</summary>
public sealed record ScoreFact(Guid Id, string Source, string? TargetLevel, int Points, DateOnly WeekStart, DateTimeOffset EarnedAt);

public sealed record ScoreTotal(int Points, DateTimeOffset? ReachedAt);

public sealed record MemberScore(Guid UserId, Guid MemberId, string Name, int Points, int AllTimePoints, DateTimeOffset? ReachedAt, bool Listed);

public sealed record RankedMember(MemberScore Member, int? Rank);

/// <summary>What one attempt or report earned. <paramref name="Reason"/> says why it earned 0.</summary>
public sealed record SignalPointsView(int Earned, string? Reason, string? NewTier);

/// <summary><paramref name="Counted"/> is false when three higher Interviews already count in that week.</summary>
public sealed record ReportSignalPointsView(int Earned, bool Counted, string? NewTier);

public static class LeaderboardRules
{
    public const int CodingPassPoints = 10;

    public const int CountedInterviewsPerWeek = 3;

    public const int RivalBonusPoints = 5;

    public const int CountedRivalBonusesPerWeek = 3;

    public const int MinAnsweredTurns = 3;

    public const int BoardSize = 50;

    public const int MaxFollows = 100;

    public const int KudosPerDay = 30;

    public const int MaxOpenChallenges = 5;

    public static readonly TimeSpan ChallengeLifetime = TimeSpan.FromDays(7);

    private static readonly (string Name, int From)[] Tiers =
    [
        ("Bronze", 0),
        ("Silver", 80),
        ("Gold", 600),
        ("Platinum", 1500),
        ("Diamond", 3000),
    ];

    public static int InterviewPoints(decimal overall) =>
        (int)Math.Round(overall * 10, MidpointRounding.AwayFromZero);

    public static DateOnly WeekStart(DateTimeOffset instant) =>
        DateOnly.FromDateTime(ProgressActivityRules.ManilaWeek(instant).WeekStart.DateTime);

    /// <summary>The board query in LeaderboardReadService applies the same order in SQL.</summary>
    public static IReadOnlySet<Guid> CountedIds(IReadOnlyCollection<ScoreFact> events) =>
        events
            .GroupBy(row => (row.Source, row.WeekStart))
            .SelectMany(group => group.Key.Source switch
            {
                ScoreSources.InterviewReport => group.OrderByDescending(row => row.Points)
                    .ThenBy(row => row.EarnedAt)
                    .ThenBy(row => row.Id)
                    .Take(CountedInterviewsPerWeek),
                ScoreSources.RivalBonus => group.OrderBy(row => row.EarnedAt)
                    .ThenBy(row => row.Id)
                    .Take(CountedRivalBonusesPerWeek),
                _ => group.AsEnumerable(),
            })
            .Select(row => row.Id)
            .ToHashSet();

    public static ScoreTotal Total(IReadOnlyCollection<ScoreFact> events, DateOnly? week, string? targetLevel)
    {
        var counted = CountedIds(events);
        var included = events
            .Where(row => counted.Contains(row.Id)
                && (week is null || row.WeekStart == week)
                && (targetLevel is null || row.TargetLevel == targetLevel))
            .ToList();
        return new ScoreTotal(
            included.Sum(row => row.Points),
            included.Count == 0 ? null : included.Max(row => row.EarnedAt));
    }

    public static string Tier(int allTimePoints) => Tiers[TierIndex(allTimePoints)].Name;

    public static (string Name, int PointsNeeded)? NextTier(int allTimePoints)
    {
        var next = TierIndex(allTimePoints) + 1;
        return next < Tiers.Length ? (Tiers[next].Name, Tiers[next].From - allTimePoints) : null;
    }

    /// <summary>The tier that the event moved the member into, or null.</summary>
    public static string? TierReached(IReadOnlyCollection<ScoreFact> events, Guid eventId)
    {
        var target = events.FirstOrDefault(row => row.Id == eventId);
        if (target is null)
        {
            return null;
        }

        var upTo = events.Where(row => row.EarnedAt <= target.EarnedAt).ToList();
        var after = TierIndex(Total(upTo, null, null).Points);
        // A rival bonus with the same time came from this event, so it is not part of "before".
        var before = TierIndex(Total(upTo.Where(row => row.Id != eventId
            && !(row.Source == ScoreSources.RivalBonus && row.EarnedAt == target.EarnedAt)).ToList(), null, null).Points);
        return after > before ? Tiers[after].Name : null;
    }

    public static IReadOnlyList<RankedMember> Rank(IEnumerable<MemberScore> members)
    {
        var ordered = members
            .OrderByDescending(member => member.Points)
            .ThenBy(member => member.ReachedAt ?? DateTimeOffset.MaxValue)
            .ThenBy(member => member.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var ranked = new List<RankedMember>(ordered.Count);
        var ahead = 0; // listed members with points that are strictly ahead
        var tied = 0; // listed members with the same points and time as the current group
        MemberScore? previous = null;
        foreach (var member in ordered)
        {
            if (previous is null || previous.Points != member.Points || previous.ReachedAt != member.ReachedAt)
            {
                ahead += tied;
                tied = 0;
            }

            previous = member;
            ranked.Add(new RankedMember(member, member.Points > 0 ? ahead + 1 : null));
            if (member.Listed && member.Points > 0)
            {
                tied++;
            }
        }

        return ranked;
    }

    private static int TierIndex(int allTimePoints) =>
        Array.FindLastIndex(Tiers, tier => allTimePoints >= tier.From);
}
