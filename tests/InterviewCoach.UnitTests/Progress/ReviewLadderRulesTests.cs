using InterviewCoach.Application.Progress;

namespace InterviewCoach.UnitTests.Progress;

public sealed class ReviewLadderRulesTests
{
    // 20:00 Manila on 18 Dec 2026.
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    private static DateTimeOffset ManilaMidnight(int year, int month, int day) =>
        new DateTimeOffset(year, month, day, 0, 0, 0, TimeSpan.FromHours(8)).ToUniversalTime();

    [Fact]
    public void Ladder_is_1_3_7_16_35_days_with_a_one_day_skip()
    {
        Assert.Equal([1, 3, 7, 16, 35], ReviewQueueRules.LadderDays);
        Assert.Equal(4, ReviewQueueRules.MaxStep);
        Assert.Equal(1, ReviewQueueRules.SkipDays);
    }

    [Theory]
    [InlineData(0, true, 1)]
    [InlineData(1, true, 2)]
    [InlineData(3, true, 4)]
    [InlineData(4, true, 4)]
    [InlineData(9, true, 4)]
    [InlineData(-3, true, 1)]
    [InlineData(0, false, 0)]
    [InlineData(3, false, 0)]
    [InlineData(4, false, 0)]
    public void NextStep_climbs_one_step_on_recall_caps_at_the_top_and_resets_on_a_miss(
        int baseStep,
        bool recalled,
        int expected)
    {
        Assert.Equal(expected, ReviewQueueRules.NextStep(baseStep, recalled));
    }

    [Fact]
    public void Due_dates_start_at_manila_midnight_of_the_target_day()
    {
        Assert.Equal(ManilaMidnight(2026, 12, 19), ReviewQueueRules.SkipUntil(Now));
        Assert.Equal(ManilaMidnight(2026, 12, 19), ReviewQueueRules.LadderDueAt(Now, 0));
        Assert.Equal(ManilaMidnight(2026, 12, 21), ReviewQueueRules.LadderDueAt(Now, 1));
        Assert.Equal(ManilaMidnight(2026, 12, 25), ReviewQueueRules.LadderDueAt(Now, 2));
        Assert.Equal(ManilaMidnight(2027, 1, 3), ReviewQueueRules.LadderDueAt(Now, 3));
        Assert.Equal(ManilaMidnight(2027, 1, 22), ReviewQueueRules.LadderDueAt(Now, 4));
        Assert.Equal(ManilaMidnight(2027, 1, 22), ReviewQueueRules.LadderDueAt(Now, 7));

        // 23:30 UTC on 18 Dec is already 19 Dec in Manila.
        var lateUtc = new DateTimeOffset(2026, 12, 18, 23, 30, 0, TimeSpan.Zero);
        Assert.Equal(ManilaMidnight(2026, 12, 20), ReviewQueueRules.SkipUntil(lateUtc));
        Assert.Equal(TimeSpan.Zero, ReviewQueueRules.SkipUntil(lateUtc).Offset);
    }

    [Fact]
    public void A_completion_at_or_after_the_rating_holds_the_schedule()
    {
        var completedAt = Now.AddHours(-1);
        var next = Now.AddDays(5);

        var schedule = ReviewQueueRules.ScheduleRated(true, completedAt, completedAt, next, 3);
        Assert.Equal(new ReviewSchedule(next, 3), schedule);

        var missed = ReviewQueueRules.ScheduleRated(false, completedAt.AddMinutes(-5), completedAt, next, 0);
        Assert.Equal(new ReviewSchedule(next, 0), missed);
    }

    [Fact]
    public void A_legacy_two_day_completion_keeps_working()
    {
        var completedAt = Now.AddDays(-1);
        var legacyNext = completedAt.AddDays(2);

        var schedule = ReviewQueueRules.ScheduleRated(false, completedAt.AddHours(-2), completedAt, legacyNext, 0);

        Assert.Equal(legacyNext, schedule.DueAt);
        Assert.True(Now < schedule.DueAt);
    }

    [Fact]
    public void A_fresh_miss_outside_review_is_due_at_once_and_resets_the_step()
    {
        var ratedAt = Now.AddMinutes(-10);

        Assert.Equal(new ReviewSchedule(ratedAt, 0), ReviewQueueRules.ScheduleRated(false, ratedAt, null, null, 0));
        Assert.Equal(
            new ReviewSchedule(ratedAt, 0),
            ReviewQueueRules.ScheduleRated(false, ratedAt, Now.AddDays(-3), Now.AddDays(4), 3));
    }

    [Fact]
    public void A_fresh_recall_outside_review_is_scheduled_one_step_above_the_stored_step()
    {
        var ratedAt = Now;

        var first = ReviewQueueRules.ScheduleRated(true, ratedAt, null, null, 0);
        Assert.Equal(new ReviewSchedule(ManilaMidnight(2026, 12, 21), 1), first);

        var afterStep2 = ReviewQueueRules.ScheduleRated(true, ratedAt, Now.AddDays(-8), Now.AddDays(-1), 2);
        Assert.Equal(new ReviewSchedule(ManilaMidnight(2027, 1, 3), 3), afterStep2);

        var atTop = ReviewQueueRules.ScheduleRated(true, ratedAt, Now.AddDays(-40), Now.AddDays(-5), 4);
        Assert.Equal(new ReviewSchedule(ManilaMidnight(2027, 1, 22), 4), atTop);
    }

    [Fact]
    public void Reviews_in_today_review_climb_the_ladder_and_a_miss_resets_it()
    {
        // Simulates the server commit: base step from the current schedule, next step from the rating.
        var step = ReviewQueueRules.ScheduleRated(false, Now, null, null, 0).Step;
        var dueDays = new List<int>();
        foreach (var recalled in new[] { true, true, true, true, true, false, true })
        {
            step = ReviewQueueRules.NextStep(step, recalled);
            dueDays.Add(ReviewQueueRules.LadderDays[step]);
        }

        Assert.Equal([3, 7, 16, 35, 35, 1, 3], dueDays);
    }

    [Fact]
    public void Attempt_base_step_resets_when_a_newer_attempt_failed()
    {
        var completedAt = Now.AddDays(-3);

        Assert.Equal(2, ReviewQueueRules.AttemptBaseStep(completedAt.AddHours(-1), completedAt, 2));
        Assert.Equal(2, ReviewQueueRules.AttemptBaseStep(completedAt, completedAt, 2));
        Assert.Equal(0, ReviewQueueRules.AttemptBaseStep(completedAt.AddHours(1), completedAt, 2));
        Assert.Equal(0, ReviewQueueRules.AttemptBaseStep(completedAt, null, 2));
        Assert.Equal(4, ReviewQueueRules.AttemptBaseStep(completedAt, completedAt, 12));
    }

    [Fact]
    public void Outcomes_and_ratings_are_validated_per_source()
    {
        Assert.Equal("skip", ReviewQueueRules.CanonicalizeOutcome(" skip "));
        Assert.Equal("recalled", ReviewQueueRules.CanonicalizeOutcome("recalled"));
        Assert.Equal("missed", ReviewQueueRules.CanonicalizeOutcome("missed"));
        Assert.Null(ReviewQueueRules.CanonicalizeOutcome("Skip"));
        Assert.Null(ReviewQueueRules.CanonicalizeOutcome("done"));
        Assert.Null(ReviewQueueRules.CanonicalizeOutcome(null));

        Assert.False(ReviewQueueRules.IsSkippableSource("learning_plan"));
        foreach (var source in new[] { "quiz_miss", "drill", "prep_bank", "glossary", "explain_back", "coding_attempt", "practice_drill" })
        {
            Assert.True(ReviewQueueRules.IsSkippableSource(source), source);
        }

        Assert.False(ReviewQueueRules.IsSkippableSource("other"));
        Assert.True(ReviewQueueRules.IsOutcomeSource("quiz_miss"));
        Assert.True(ReviewQueueRules.IsOutcomeSource("explain_back"));
        Assert.False(ReviewQueueRules.IsOutcomeSource("drill"));
        Assert.False(ReviewQueueRules.IsOutcomeSource("coding_attempt"));
        Assert.True(ReviewQueueRules.IsRatedSource("drill"));
        Assert.True(ReviewQueueRules.IsRatedSource("prep_bank"));
        Assert.True(ReviewQueueRules.IsRatedSource("glossary"));
        Assert.False(ReviewQueueRules.IsRatedSource("quiz_miss"));

        Assert.True(ReviewQueueRules.IsValidRating("drill", "solid"));
        Assert.True(ReviewQueueRules.IsValidRating("drill", "needs-practice"));
        Assert.False(ReviewQueueRules.IsValidRating("drill", "got-it"));
        Assert.True(ReviewQueueRules.IsValidRating("prep_bank", "got-it"));
        Assert.False(ReviewQueueRules.IsValidRating("prep_bank", "strong"));
        Assert.True(ReviewQueueRules.IsValidRating("glossary", "needs-practice"));
        Assert.False(ReviewQueueRules.IsValidRating("glossary", null));
        Assert.False(ReviewQueueRules.IsValidRating("quiz_miss", "got-it"));

        Assert.True(ReviewQueueRules.IsRecalledRating("drill", "solid"));
        Assert.True(ReviewQueueRules.IsRecalledRating("drill", "strong"));
        Assert.False(ReviewQueueRules.IsRecalledRating("drill", "needs-practice"));
        Assert.True(ReviewQueueRules.IsRecalledRating("prep_bank", "got-it"));
        Assert.True(ReviewQueueRules.IsRecalledRating("glossary", "got-it"));
        Assert.False(ReviewQueueRules.IsRecalledRating("glossary", "needs-practice"));
    }
}
