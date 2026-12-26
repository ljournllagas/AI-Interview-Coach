using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.JobInterviews;

namespace InterviewCoach.UnitTests.Progress;

public sealed class InterviewDatePlanRulesTests
{
    // A Monday, so that week boundaries are easy to read.
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Fact]
    public void Queue_takes_the_five_groups_in_order_and_each_key_once()
    {
        var input = Input(
            7,
            C("due", mastery: 90, due: true),
            C("unscored"),
            C("weak-light", mastery: 30, weight: 1, order: 1),
            C("weak-heavy", mastery: 50, weight: 3, order: 2),
            C("weak-first", mastery: 40, weight: 1, order: 0),
            C("gap", mastery: 40),
            C("real", mastery: 20),
            C("strong", mastery: 95)) with
        {
            RealQuestionKeys = ["real"],
            PrepBriefMatchKeys = ["gap", "real", "not-in-profile"],
        };

        Assert.Equal(
            ["real", "gap", "weak-heavy", "weak-first", "weak-light", "unscored", "due"],
            Keys(InterviewDatePlanRules.Queue(input)));
    }

    [Fact]
    public void A_gap_match_with_mastery_60_or_more_stays_only_when_due()
    {
        var input = Input(
            7,
            C("strong", mastery: 75),
            C("boundary", mastery: 60),
            C("strong-due", mastery: 75, due: true),
            C("weak", mastery: 40)) with
        {
            PrepBriefMatchKeys = ["strong", "boundary", "strong-due", "weak"],
        };

        Assert.Equal(["strong-due", "weak"], Keys(InterviewDatePlanRules.Queue(input)));
    }

    [Fact]
    public void With_empty_groups_the_queue_holds_all_competencies_lowest_mastery_first()
    {
        var input = Input(
            7,
            C("a", mastery: 90),
            C("b", mastery: 70, weight: 1, order: 0),
            C("c", mastery: 70, weight: 2, order: 1),
            C("d", mastery: 60));

        Assert.Equal(["d", "c", "b", "a"], Keys(InterviewDatePlanRules.Queue(input)));
    }

    [Fact]
    public void Seven_days_away_is_one_review_week_with_the_full_interview()
    {
        var result = InterviewDatePlanRules.Build(Input(7, Four()));

        Assert.Equal("long", result.State);
        Assert.Equal(7, result.DaysUntil);
        Assert.Empty(result.Days);
        var week = Assert.Single(result.Weeks);
        Assert.Equal(Today, week.WeekStart);
        Assert.True(week.Review);
        Assert.Equal(["q0", "q1", "q2"], Keys(week.Competencies));
        Assert.Equal([new PlanPractice(45, InterviewModes.Interview)], week.Practice);
    }

    [Fact]
    public void Each_week_takes_the_next_competencies_and_wraps_and_the_last_week_reviews_the_first()
    {
        var result = InterviewDatePlanRules.Build(Input(21, Four()));

        Assert.Equal([Today, Today.AddDays(7), Today.AddDays(14)], result.Weeks.Select(week => week.WeekStart));
        Assert.Equal(["q0", "q1", "q2"], Keys(result.Weeks[0].Competencies));
        Assert.Equal(["q3", "q0", "q1"], Keys(result.Weeks[1].Competencies));
        Assert.Equal(["q0", "q1", "q2"], Keys(result.Weeks[2].Competencies));
        Assert.Equal([false, false, true], result.Weeks.Select(week => week.Review));
        Assert.Equal([new PlanPractice(30, InterviewModes.Learning)], result.Weeks[0].Practice);
        Assert.Equal([new PlanPractice(45, InterviewModes.Interview)], result.Weeks[2].Practice);
        Assert.Equal(0, result.HiddenWeeks);
    }

    [Fact]
    public void A_short_queue_does_not_repeat_a_competency_in_one_week()
    {
        var input = Input(21, C("q0", mastery: 10), C("q1", mastery: 20, order: 1)) with { HoursPerWeek = 9 };

        var result = InterviewDatePlanRules.Build(input);

        Assert.All(result.Weeks, week => Assert.Equal(["q0", "q1"], Keys(week.Competencies)));
    }

    [Theory]
    [InlineData(26 * 7, 26, 0)]
    [InlineData(27 * 7, 26, 1)]
    [InlineData(30 * 7, 26, 4)]
    public void More_than_26_weeks_show_the_first_25_and_the_last(int days, int shown, int hidden)
    {
        var result = InterviewDatePlanRules.Build(Input(days, Four()));

        Assert.Equal(shown, result.Weeks.Count);
        Assert.Equal(hidden, result.HiddenWeeks);
        Assert.Equal(Today.AddDays(24 * 7), result.Weeks[24].WeekStart);
        Assert.Equal(InterviewDatePlanRules.Week(Today.AddDays(days - 1)).WeekStart, result.Weeks[^1].WeekStart);
        Assert.True(result.Weeks[^1].Review);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(3, 2)]
    [InlineData(4, 3)]
    [InlineData(8, 3)]
    [InlineData(9, 4)]
    [InlineData(40, 4)]
    public void Hours_each_week_set_the_weekly_count(int hours, int count)
    {
        var input = Input(7, Six()) with { HoursPerWeek = hours };

        Assert.Equal(count, InterviewDatePlanRules.Build(input).Weeks[0].Competencies.Count);
    }

    [Theory]
    [InlineData(2026, 12, 28, 2026, 12, 28)]
    [InlineData(2027, 1, 3, 2026, 12, 28)]
    [InlineData(2027, 1, 4, 2027, 1, 4)]
    public void A_week_runs_from_monday_to_sunday(int year, int month, int day, int startYear, int startMonth, int startDay)
    {
        var start = new DateOnly(startYear, startMonth, startDay);

        Assert.Equal((start, start.AddDays(7)), InterviewDatePlanRules.Week(new DateOnly(year, month, day)));
    }

    [Fact]
    public void Five_days_away_deals_the_first_three_to_the_study_days()
    {
        var result = InterviewDatePlanRules.Build(Input(5, Six()));

        Assert.Equal("short", result.State);
        Assert.Empty(result.Weeks);
        Assert.Equal(Enumerable.Range(0, 6).Select(Today.AddDays), result.Days.Select(day => day.Date));
        Assert.Equal(["study", "study", "study", "review", "review", "interview"], result.Days.Select(day => day.Kind));
        Assert.Equal(["q0"], Keys(result.Days[0].Competencies));
        Assert.Equal(["q1"], Keys(result.Days[1].Competencies));
        Assert.Equal(["q2"], Keys(result.Days[2].Competencies));
        Assert.Equal(["q0", "q1", "q2"], Keys(result.Days[3].Competencies));
        Assert.Equal([new PlanPractice(45, InterviewModes.Interview)], result.Days[0].Practice);
        Assert.Equal([new PlanPractice(15, InterviewModes.Learning)], result.Days[4].Practice);
        Assert.All(result.Days.Skip(1).Take(3), day => Assert.Empty(day.Practice));
        Assert.Empty(result.Days[5].Practice);
        Assert.Equal([true, false, false, false, false, true], result.Days.Select(day => day.PrepBrief));
    }

    [Fact]
    public void One_day_away_makes_today_the_study_day_with_no_practice()
    {
        var result = InterviewDatePlanRules.Build(Input(1, Six()));

        Assert.Equal(["study", "interview"], result.Days.Select(day => day.Kind));
        Assert.Equal(["q0", "q1", "q2"], Keys(result.Days[0].Competencies));
        Assert.All(result.Days, day => Assert.Empty(day.Practice));
    }

    [Fact]
    public void Two_days_away_has_one_study_day_and_a_review_day_with_a_short_practice()
    {
        var result = InterviewDatePlanRules.Build(Input(2, Six()));

        Assert.Equal(["study", "review", "interview"], result.Days.Select(day => day.Kind));
        Assert.Equal(["q0", "q1", "q2"], Keys(result.Days[0].Competencies));
        Assert.Equal(["q0", "q1", "q2"], Keys(result.Days[1].Competencies));
        Assert.Empty(result.Days[0].Practice);
        Assert.Equal([new PlanPractice(15, InterviewModes.Learning)], result.Days[1].Practice);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(6, true)]
    public void Today_offers_the_full_interview_only_three_to_six_days_away(int days, bool offered)
    {
        var result = InterviewDatePlanRules.Build(Input(days, Six()));

        Assert.Equal(offered, result.Days[0].Practice.Contains(new PlanPractice(45, InterviewModes.Interview)));
    }

    [Fact]
    public void The_interview_day_lists_at_most_three_weak_competencies_lowest_first()
    {
        var result = InterviewDatePlanRules.Build(Input(
            0,
            C("forty", mastery: 40),
            C("ten-light", mastery: 10, weight: 1, order: 1),
            C("ten-heavy", mastery: 10, weight: 2, order: 2),
            C("fifty", mastery: 50),
            C("unscored"),
            C("sixty", mastery: 60, due: true)));

        var day = Assert.Single(result.Days);
        Assert.Equal("interview", day.Kind);
        Assert.Equal(Today, day.Date);
        Assert.Equal(["ten-heavy", "ten-light", "forty"], Keys(day.Competencies));
        Assert.True(day.PrepBrief);
        Assert.Empty(day.Practice);
    }

    [Fact]
    public void An_interview_day_with_no_weak_competency_and_no_job_is_empty()
    {
        var input = Input(0, C("unscored"), C("strong", mastery: 80)) with { HasActiveJob = false };

        var day = Assert.Single(InterviewDatePlanRules.Build(input).Days);

        Assert.Empty(day.Competencies);
        Assert.False(day.PrepBrief);
    }

    [Fact]
    public void A_design_round_with_a_problem_links_its_30_and_45_minute_practice_to_a_design_round()
    {
        var input = Input(5, Six()) with { RoundType = JobInterviewRoundTypes.Design, DesignRoundAvailable = true };

        var shortPlan = InterviewDatePlanRules.Build(input);
        var longPlan = InterviewDatePlanRules.Build(input with { InterviewDate = Today.AddDays(21) });

        Assert.Equal([new PlanPractice(45, InterviewModes.Interview, "design_round")], shortPlan.Days[0].Practice);
        Assert.Equal([new PlanPractice(15, InterviewModes.Learning)], shortPlan.Days[4].Practice);
        Assert.Equal([new PlanPractice(30, InterviewModes.Learning, "design_round")], longPlan.Weeks[0].Practice);
        Assert.Equal([new PlanPractice(45, InterviewModes.Interview, "design_round")], longPlan.Weeks[^1].Practice);
    }

    [Theory]
    [InlineData(JobInterviewRoundTypes.Design, false)]
    [InlineData(JobInterviewRoundTypes.Technical, true)]
    public void Other_plans_keep_the_normal_practice(string roundType, bool available)
    {
        var plan = InterviewDatePlanRules.Build(
            Input(21, Six()) with { RoundType = roundType, DesignRoundAvailable = available });

        Assert.All(plan.Weeks.SelectMany(week => week.Practice), practice => Assert.Null(practice.Format));
    }

    [Theory]
    [InlineData(JobInterviewRoundTypes.Behavioral)]
    [InlineData(JobInterviewRoundTypes.Final)]
    public void Behavioral_and_final_rounds_have_30_minute_practice(string roundType)
    {
        var shortPlan = InterviewDatePlanRules.Build(Input(5, Six()) with { RoundType = roundType });
        var longPlan = InterviewDatePlanRules.Build(Input(21, Six()) with { RoundType = roundType });

        Assert.Equal([new PlanPractice(30, InterviewModes.Learning)], shortPlan.Days[4].Practice);
        Assert.Equal([new PlanPractice(45, InterviewModes.Interview)], shortPlan.Days[0].Practice);
        Assert.Equal([new PlanPractice(30, InterviewModes.Learning)], longPlan.Weeks[0].Practice);
        Assert.Equal([new PlanPractice(45, InterviewModes.Interview)], longPlan.Weeks[^1].Practice);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(21)]
    public void An_unselected_profile_gets_no_practice(int days)
    {
        var result = InterviewDatePlanRules.Build(Input(days, Six()) with { ProfileSelected = false });

        Assert.All(result.Days, day => Assert.Empty(day.Practice));
        Assert.All(result.Weeks, week => Assert.Empty(week.Practice));
        Assert.NotEmpty(result.Days.Count > 0 ? result.Days[0].Competencies : result.Weeks[0].Competencies);
    }

    [Theory]
    [InlineData(JobInterviewStatuses.Done, 7, true, "closed")]
    [InlineData(JobInterviewStatuses.Cancelled, 0, true, "closed")]
    [InlineData(JobInterviewStatuses.Done, -1, false, "closed")]
    [InlineData(JobInterviewStatuses.Planned, -1, true, "passed")]
    [InlineData(JobInterviewStatuses.Planned, -1, false, "passed")]
    [InlineData(JobInterviewStatuses.Planned, 7, false, "profileUnavailable")]
    public void Closed_passed_and_unavailable_rows_have_no_weeks_and_no_days(
        string status, int days, bool profileActive, string state)
    {
        var input = Input(days, Six()) with { Status = status, ProfileActive = profileActive };

        var result = InterviewDatePlanRules.Build(input);

        Assert.Equal(state, result.State);
        Assert.Empty(result.Weeks);
        Assert.Empty(result.Days);
    }

    [Theory]
    [InlineData(21)]
    [InlineData(5)]
    public void A_competency_that_reaches_60_leaves_the_current_plan_and_the_next_takes_its_place(int days)
    {
        var before = InterviewDatePlanRules.Build(Input(days, Four()));
        var raised = Four();
        raised[0] = raised[0] with { MasteryScore = 60 };
        var after = InterviewDatePlanRules.Build(Input(days, raised));

        Assert.Equal(["q0", "q1", "q2"], Current(before));
        Assert.Equal(["q1", "q2", "q3"], Current(after));
        Assert.DoesNotContain("q0", after.Days.SelectMany(day => Keys(day.Competencies)));
        Assert.DoesNotContain("q0", Keys(after.Weeks.Take(1).SelectMany(week => week.Competencies).ToList()));
    }

    // The current week, or the study days of a short plan.
    private static string[] Current(InterviewPlanResult result) => result.State == "long"
        ? Keys(result.Weeks[0].Competencies)
        : result.Days.Where(day => day.Kind == "study").SelectMany(day => Keys(day.Competencies)).ToArray();

    private static string[] Keys(IReadOnlyList<PlanCompetency> competencies) =>
        competencies.Select(competency => competency.Key).ToArray();

    private static PlanCompetencyInput C(
        string key, int? mastery = null, decimal weight = 1, int order = 0, bool due = false) =>
        new(key, key, weight, order, mastery, due);

    private static PlanCompetencyInput[] Four() =>
        [.. Enumerable.Range(0, 4).Select(i => C($"q{i}", mastery: 10 + i, weight: 10 - i, order: i))];

    private static PlanCompetencyInput[] Six() =>
        [.. Enumerable.Range(0, 6).Select(i => C($"q{i}", mastery: 10 + i, weight: 10 - i, order: i))];

    private static InterviewPlanInput Input(int daysAway, params PlanCompetencyInput[] competencies) => new(
        Today,
        Today.AddDays(daysAway),
        JobInterviewStatuses.Planned,
        JobInterviewRoundTypes.Technical,
        HoursPerWeek: 5,
        ProfileActive: true,
        ProfileSelected: true,
        HasActiveJob: true,
        competencies,
        RealQuestionKeys: [],
        PrepBriefMatchKeys: []);
}
