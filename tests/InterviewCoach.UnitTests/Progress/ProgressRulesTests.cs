using InterviewCoach.Application.Interviews;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.Interviews;

namespace InterviewCoach.UnitTests.Progress;

public sealed class ProgressRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void No_completed_reports_returns_empty_views()
    {
        var overview = ProgressRules.BuildOverview([]);

        Assert.Empty(overview.RecentReports);
        Assert.Empty(overview.Comparable);
        Assert.Null(overview.Latest);
        Assert.Null(overview.Previous);
        Assert.Null(overview.Delta);
        Assert.Empty(overview.Dimensions);
        Assert.Empty(overview.RecurringGaps);
    }

    [Fact]
    public void One_comparable_report_has_latest_but_no_previous_or_delta()
    {
        var report = Report(
            endedAt: Now,
            overall: 7m,
            dimensions: [Dimension("technical_accuracy", 8m, true, "Technical Accuracy")],
            weaknesses: ["Missing monitoring"]);

        var overview = ProgressRules.BuildOverview([report]);

        var recent = Assert.Single(overview.RecentReports);
        Assert.True(recent.Comparable);
        Assert.Equal(report.InterviewId, recent.InterviewId);
        Assert.Equal(InterviewModes.Interview, recent.Mode);

        var comparable = Assert.Single(overview.Comparable);
        Assert.Equal(report.InterviewId, overview.Latest!.InterviewId);
        Assert.Equal(comparable, overview.Latest);
        Assert.Null(overview.Previous);
        Assert.Null(overview.Delta);

        var dimension = Assert.Single(overview.Dimensions);
        Assert.Equal("technical_accuracy", dimension.Key);
        Assert.Equal("Technical Accuracy", dimension.DisplayName);
        Assert.Equal(8m, dimension.Score);
        Assert.Equal(1, dimension.AssessedCount);
        Assert.Equal(report.InterviewId, dimension.LatestInterviewId);

        var gap = Assert.Single(overview.RecurringGaps);
        Assert.Equal("Missing monitoring", gap.Label);
        Assert.Equal(1, gap.Count);
        Assert.Equal(report.InterviewId, gap.LatestInterviewId);
    }

    [Fact]
    public void Two_comparable_reports_compute_delta_and_average_only_assessed_dimensions()
    {
        var older = Report(
            endedAt: Now,
            overall: 6.8m,
            dimensions:
            [
                Dimension("technical_accuracy", 7m, true, "Technical Accuracy Old"),
                Dimension("depth_of_knowledge", 6m, true, "Depth of Knowledge"),
                Dimension("communication_clarity", 10m, false, "Communication Clarity"),
            ]);
        var newer = Report(
            endedAt: Now.AddDays(1),
            overall: 7.5m,
            dimensions:
            [
                Dimension("technical_accuracy", 8m, true, "Technical Accuracy"),
                Dimension("depth_of_knowledge", 4m, false, "Depth of Knowledge"),
            ]);

        var overview = ProgressRules.BuildOverview([newer, older]);

        Assert.Equal([older.InterviewId, newer.InterviewId], overview.Comparable.Select(item => item.InterviewId));
        Assert.Equal(newer.InterviewId, overview.Latest!.InterviewId);
        Assert.Equal(older.InterviewId, overview.Previous!.InterviewId);
        Assert.Equal(7.5m, overview.Latest.Overall);
        Assert.Equal(0.7m, overview.Delta);

        Assert.Equal(2, overview.Dimensions.Count);
        Assert.Equal("depth_of_knowledge", overview.Dimensions[0].Key);
        Assert.Equal(6m, overview.Dimensions[0].Score);
        Assert.Equal(1, overview.Dimensions[0].AssessedCount);
        Assert.Equal(older.InterviewId, overview.Dimensions[0].LatestInterviewId);
        Assert.Equal("technical_accuracy", overview.Dimensions[1].Key);
        Assert.Equal("Technical Accuracy", overview.Dimensions[1].DisplayName);
        Assert.Equal(7.5m, overview.Dimensions[1].Score);
        Assert.Equal(2, overview.Dimensions[1].AssessedCount);
        Assert.Equal(newer.InterviewId, overview.Dimensions[1].LatestInterviewId);
    }

    [Fact]
    public void Dimension_averages_round_away_from_zero_and_order_by_score_then_key()
    {
        var reports = Enumerable.Range(0, 4)
            .Select(index => Report(
                endedAt: Now.AddDays(index),
                overall: 7m,
                dimensions:
                [
                    Dimension("z_key", index == 0 ? 8m : 7m, true, "Z"),
                    Dimension("a_key", index == 0 ? 8m : 7m, true, "A"),
                    Dimension("m_key", 8m, true, "M"),
                ]))
            .ToList();

        var overview = ProgressRules.BuildOverview(reports);

        Assert.Equal(7.3m, overview.Dimensions[0].Score);
        Assert.Equal(7.3m, overview.Dimensions[1].Score);
        Assert.Equal("a_key", overview.Dimensions[0].Key);
        Assert.Equal("z_key", overview.Dimensions[1].Key);
        Assert.Equal("m_key", overview.Dimensions[2].Key);
        Assert.Equal(8m, overview.Dimensions[2].Score);
    }

    [Fact]
    public void Cohort_excludes_other_modes_levels_and_rubrics_and_takes_newest_ten_chronologically()
    {
        var reports = Enumerable.Range(1, 12)
            .Select(day => Report(
                endedAt: Now.AddDays(day),
                overall: day,
                targetLevel: InterviewTargetLevels.Mid,
                rubricVersion: "1",
                mode: InterviewModes.Interview))
            .ToList();
        reports.Add(Report(endedAt: Now.AddHours(-1), overall: 1m, targetLevel: InterviewTargetLevels.Senior));
        reports.Add(Report(endedAt: Now.AddHours(-2), overall: 1m, rubricVersion: "2"));
        reports.Add(Report(endedAt: Now.AddDays(20), overall: 1m, mode: InterviewModes.Learning));
        reports.Add(Report(endedAt: Now.AddDays(21), overall: 1m, targetLevel: InterviewTargetLevels.AiAssessed));

        var overview = ProgressRules.BuildOverview(reports);

        Assert.Equal(10, overview.Comparable.Count);
        Assert.Equal(
            Enumerable.Range(3, 10).Select(day => Now.AddDays(day)),
            overview.Comparable.Select(item => item.EndedAt));
        Assert.Equal(12m, overview.Latest!.Overall);
        Assert.Equal(11m, overview.Previous!.Overall);
        Assert.Equal(1.0m, overview.Delta);
    }

    [Fact]
    public void Recent_reports_take_newest_ten_ordered_by_ended_at_then_interview_id()
    {
        var ties = new[]
        {
            Report(id: Guid.Parse("00000000-0000-0000-0000-000000000001"), endedAt: Now.AddDays(20), mode: InterviewModes.Learning),
            Report(id: Guid.Parse("00000000-0000-0000-0000-000000000002"), endedAt: Now.AddDays(20), mode: InterviewModes.Learning),
        };
        var reports = Enumerable.Range(1, 11)
            .Select(day => Report(endedAt: Now.AddDays(day), overall: day))
            .ToList();
        reports.AddRange(ties);

        var overview = ProgressRules.BuildOverview(reports);

        Assert.Equal(10, overview.RecentReports.Count);
        Assert.Equal(ties[0].InterviewId, overview.RecentReports[0].InterviewId);
        Assert.Equal(ties[1].InterviewId, overview.RecentReports[1].InterviewId);
        Assert.Equal(Now.AddDays(4), overview.RecentReports[^1].EndedAt);
        Assert.False(overview.RecentReports[0].Comparable);
        Assert.True(overview.RecentReports.Single(report => report.EndedAt == Now.AddDays(10)).Comparable);
    }

    [Fact]
    public void Recurring_gaps_are_grouped_case_insensitively_with_newest_label_and_ordered()
    {
        var newest = Report(
            endedAt: Now.AddDays(4),
            weaknesses:
            [
                "  rarely   MENTIONS monitoring ",
                "Missing trade-offs",
                "Weak A",
                " Weak A ",
                "",
                "   ",
            ]);
        var older = Report(
            endedAt: Now.AddDays(3),
            weaknesses:
            [
                "Rarely mentions monitoring",
                "missing trade-offs",
                "Weak A",
                "Weak B",
            ]);
        var oldest = Report(
            endedAt: Now.AddDays(2),
            weaknesses:
            [
                "Rarely mentions monitoring",
                "Weak B",
                "Weak C",
                "Weak D",
            ]);
        var learning = Report(
            endedAt: Now.AddDays(30),
            mode: InterviewModes.Learning,
            weaknesses: ["Learning gap"]);
        var aiAssessed = Report(
            endedAt: Now.AddDays(31),
            targetLevel: InterviewTargetLevels.AiAssessed,
            weaknesses: ["AI assessed gap"]);

        var overview = ProgressRules.BuildOverview([newest, older, oldest, learning, aiAssessed]);

        Assert.Equal(4, overview.RecurringGaps.Count);
        Assert.Equal("rarely MENTIONS monitoring", overview.RecurringGaps[0].Label);
        Assert.Equal(3, overview.RecurringGaps[0].Count);
        Assert.Equal(newest.InterviewId, overview.RecurringGaps[0].LatestInterviewId);
        Assert.Equal("Missing trade-offs", overview.RecurringGaps[1].Label);
        Assert.Equal(2, overview.RecurringGaps[1].Count);
        Assert.Equal(newest.InterviewId, overview.RecurringGaps[1].LatestInterviewId);
        Assert.Equal("Weak A", overview.RecurringGaps[2].Label);
        Assert.Equal("Weak B", overview.RecurringGaps[3].Label);
        Assert.Equal(older.InterviewId, overview.RecurringGaps[3].LatestInterviewId);
        Assert.DoesNotContain(overview.RecurringGaps, gap => gap.Label.Contains("Learning", StringComparison.Ordinal));
        Assert.DoesNotContain(overview.RecurringGaps, gap => gap.Label.Contains("AI assessed", StringComparison.Ordinal));
    }

    [Fact]
    public void A_design_round_is_listed_but_leaves_trend_dimensions_and_gaps_alone()
    {
        var standard = Report(overall: 6m, endedAt: Now.AddDays(-1), weaknesses: ["Slow."]);
        var design = Report(overall: 9m, weaknesses: ["No queue."], dimensions: [Dimension("depth", 9m, true)])
            with { Format = InterviewFormats.DesignRound };

        var overview = ProgressRules.BuildOverview([standard, design]);

        Assert.Equal(standard.InterviewId, Assert.Single(overview.Comparable).InterviewId);
        Assert.Null(overview.Delta);
        Assert.Empty(overview.Dimensions);
        Assert.Equal(["Slow."], overview.RecurringGaps.Select(gap => gap.Label));
        Assert.Equal(["design_round", "standard"], overview.RecentReports.Select(report => report.Format));
        Assert.Equal([false, true], overview.RecentReports.Select(report => report.Comparable));
    }

    private static CompletedProgressReport Report(
        Guid? id = null,
        DateTimeOffset? endedAt = null,
        decimal overall = 7m,
        string targetLevel = InterviewTargetLevels.Mid,
        string rubricVersion = "1",
        string mode = InterviewModes.Interview,
        IReadOnlyList<ReportDimensionView>? dimensions = null,
        IReadOnlyList<string>? weaknesses = null) =>
        new(
            id ?? Guid.NewGuid(),
            endedAt ?? Now,
            targetLevel,
            rubricVersion,
            mode,
            overall,
            dimensions ?? [],
            weaknesses ?? []);

    private static ReportDimensionView Dimension(
        string key,
        decimal? score,
        bool assessed,
        string? displayName = null) =>
        new(key, displayName ?? key, score is null ? null : (int)score.Value, assessed, 0.2m, "Evidence.");
}
