using InterviewCoach.Application.Leaderboards;

namespace InterviewCoach.UnitTests.Leaderboards;

public sealed class LeaderboardRulesTests
{
    private static readonly DateOnly Week = new(2026, 12, 21);
    private static readonly DateTimeOffset Base = new(2026, 12, 21, 3, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("1.0", 10)]
    [InlineData("7.5", 75)]
    [InlineData("7.45", 75)]
    [InlineData("10.0", 100)]
    public void InterviewPoints_is_the_overall_score_times_10(string overall, int points) =>
        Assert.Equal(points, LeaderboardRules.InterviewPoints(decimal.Parse(overall, System.Globalization.CultureInfo.InvariantCulture)));

    [Theory]
    [InlineData("2026-12-20T15:59:59Z", "2026-12-14")] // Sunday 23:59 Manila
    [InlineData("2026-12-20T16:00:00Z", "2026-12-21")] // Monday 00:00 Manila
    public void WeekStart_is_the_Manila_Monday(string instant, string monday) =>
        Assert.Equal(
            DateOnly.Parse(monday),
            LeaderboardRules.WeekStart(DateTimeOffset.Parse(instant)));

    [Fact]
    public void Only_the_three_highest_interviews_of_a_week_count()
    {
        var events = new[] { Interview(90), Interview(80), Interview(70), Interview(60), CodingPass() };

        Assert.Equal(250, LeaderboardRules.Total(events, Week, null).Points);
        // Deleting the 90 promotes the 60.
        Assert.Equal(220, LeaderboardRules.Total(events[1..], Week, null).Points);
    }

    [Fact]
    public void The_limit_applies_to_each_week()
    {
        var lastWeek = Week.AddDays(-7);
        var events = new[]
        {
            Interview(90), Interview(80), Interview(70),
            Interview(60, week: lastWeek),
        };

        Assert.Equal(300, LeaderboardRules.Total(events, null, null).Points);
        Assert.Equal(60, LeaderboardRules.Total(events, lastWeek, null).Points);
    }

    [Fact]
    public void The_earlier_of_equal_interviews_counts()
    {
        var events = Enumerable.Range(0, 4).Select(minute => Interview(70, minutes: minute)).ToArray();

        var counted = LeaderboardRules.CountedIds(events);

        Assert.Contains(events[0].Id, counted);
        Assert.DoesNotContain(events[3].Id, counted);
    }

    [Fact]
    public void Only_the_first_three_rival_bonuses_of_a_week_count()
    {
        // Out of earned order, so that the order of the list cannot decide.
        var events = new[] { RivalBonus(3), RivalBonus(0), RivalBonus(2), RivalBonus(1), RivalBonus(4, Week.AddDays(7)) };

        Assert.Equal(20, LeaderboardRules.Total(events, null, null).Points);
        Assert.DoesNotContain(events[0].Id, LeaderboardRules.CountedIds(events));
        Assert.Equal(0, LeaderboardRules.Total(events, null, "senior").Points);
    }

    [Fact]
    public void Total_reports_the_latest_counted_time()
    {
        var events = new[] { CodingPass(minutes: 5), Interview(90, minutes: 1) };

        Assert.Equal(Base.AddMinutes(5), LeaderboardRules.Total(events, Week, null).ReachedAt);
        Assert.Null(LeaderboardRules.Total([], Week, null).ReachedAt);
    }

    [Fact]
    public void A_level_tab_counts_only_counted_interviews_of_that_level()
    {
        Assert.Equal(0, LeaderboardRules.Total([CodingPass()], Week, "senior").Points);
        Assert.Equal(0, LeaderboardRules.Total([Interview(80, level: "ai_assessed")], Week, "senior").Points);
        Assert.Equal(70, LeaderboardRules.Total([Interview(70, level: "senior")], Week, "senior").Points);

        // The senior Interview is not one of the three highest, so it does not count on its tab.
        var events = new[]
        {
            Interview(90, level: "junior"), Interview(80, level: "junior"), Interview(70, level: "junior"),
            Interview(60, level: "senior"),
        };
        Assert.Equal(0, LeaderboardRules.Total(events, Week, "senior").Points);
    }

    [Theory]
    [InlineData(0, "Bronze")]
    [InlineData(79, "Bronze")]
    [InlineData(80, "Silver")]
    [InlineData(599, "Silver")]
    [InlineData(600, "Gold")]
    [InlineData(1499, "Gold")]
    [InlineData(1500, "Platinum")]
    [InlineData(2999, "Platinum")]
    [InlineData(3000, "Diamond")]
    public void Tier_follows_the_all_time_points(int points, string tier) =>
        Assert.Equal(tier, LeaderboardRules.Tier(points));

    [Fact]
    public void NextTier_gives_the_points_still_needed()
    {
        Assert.Equal(("Silver", 1), LeaderboardRules.NextTier(79));
        Assert.Equal(("Gold", 520), LeaderboardRules.NextTier(80));
        Assert.Null(LeaderboardRules.NextTier(3000));
    }

    [Fact]
    public void TierReached_names_the_tier_only_for_the_event_that_crossed_it()
    {
        var passes = Enumerable.Range(0, 8).Select(minute => CodingPass(minutes: minute)).ToArray();

        Assert.Equal("Silver", LeaderboardRules.TierReached(passes, passes[7].Id));
        Assert.Null(LeaderboardRules.TierReached(passes, passes[6].Id));
    }

    [Fact]
    public void TierReached_keeps_the_note_when_rival_bonuses_have_the_time_of_the_pass()
    {
        var passes = Enumerable.Range(0, 8).Select(minute => CodingPass(minutes: minute)).ToArray();
        // A completion gives its bonus the time of the pass. 70 before, 90 after.
        var events = passes.Append(RivalBonus(7)).Append(RivalBonus(7)).ToArray();

        Assert.Equal("Silver", LeaderboardRules.TierReached(events, passes[7].Id));
    }

    [Fact]
    public void Tier_drops_when_an_event_is_removed()
    {
        var passes = Enumerable.Range(0, 8).Select(minute => CodingPass(minutes: minute)).ToArray();

        Assert.Equal("Silver", LeaderboardRules.Tier(LeaderboardRules.Total(passes, null, null).Points));
        Assert.Equal("Bronze", LeaderboardRules.Tier(LeaderboardRules.Total(passes[1..], null, null).Points));
    }

    [Fact]
    public void Rank_orders_by_points_then_time_and_shares_equal_ranks()
    {
        var ranked = LeaderboardRules.Rank(
        [
            Member("D", 0, null),
            Member("C", 50, Base),
            Member("H", 75, Base, listed: false),
            Member("B", 100, Base),
            Member("A", 100, Base),
        ]);

        Assert.Equal(["A", "B", "H", "C", "D"], ranked.Select(row => row.Member.Name));
        Assert.Equal([1, 1, 3], ranked.Where(row => row.Member.Listed && row.Member.Points > 0).Select(row => row.Rank!.Value));
        Assert.Null(ranked.Single(row => row.Member.Name == "D").Rank);
        Assert.Equal(3, ranked.Single(row => row.Member.Name == "H").Rank);
    }

    [Fact]
    public void Rank_puts_the_member_who_reached_the_total_first_ahead()
    {
        var ranked = LeaderboardRules.Rank([Member("A", 100, Base.AddMinutes(1)), Member("B", 100, Base)]);

        Assert.Equal(["B", "A"], ranked.Select(row => row.Member.Name));
        Assert.Equal([1, 2], ranked.Select(row => row.Rank!.Value));
    }

    private static ScoreFact Interview(int points, int minutes = 0, string level = "mid", DateOnly? week = null) =>
        new(Guid.NewGuid(), ScoreSources.InterviewReport, level, points, week ?? Week, Base.AddMinutes(minutes));

    private static ScoreFact CodingPass(int minutes = 0) =>
        new(Guid.NewGuid(), ScoreSources.CodingPass, null, LeaderboardRules.CodingPassPoints, Week, Base.AddMinutes(minutes));

    private static ScoreFact RivalBonus(int minutes, DateOnly? week = null) =>
        new(Guid.NewGuid(), ScoreSources.RivalBonus, null, LeaderboardRules.RivalBonusPoints, week ?? Week, Base.AddMinutes(minutes));

    private static MemberScore Member(string name, int points, DateTimeOffset? reachedAt, bool listed = true) =>
        new(Guid.NewGuid(), Guid.NewGuid(), name, points, points, reachedAt, listed);
}
