using System.Globalization;
using System.Text.RegularExpressions;
using InterviewCoach.Application.Progress;
using InterviewCoach.UnitTests.CareerProfiles;

namespace InterviewCoach.UnitTests.Progress;

public sealed class ReadinessRulesTests
{
    private static readonly DateTimeOffset Base = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("junior", 5)]
    [InlineData("mid", 6)]
    [InlineData("senior", 7.5)]
    [InlineData("architect", 8.5)]
    public void Target_score_of_each_level(string level, double expected) =>
        Assert.Equal((decimal)expected, ReadinessRules.TargetScore(level));

    [Fact]
    public void An_unknown_level_has_no_target_score() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ReadinessRules.TargetScore("ai_assessed"));

    [Fact]
    public void Target_scores_equal_the_report_page()
    {
        var source = File.ReadAllText(RepoPaths.StudyPromptSource);
        var block = Regex.Match(source, @"const levelTargets[^{]*\{(?<body>[^}]*)\}").Groups["body"].Value;
        var targets = Regex.Matches(block, @"(\w+):\s*([\d.]+)").ToDictionary(
            match => match.Groups[1].Value,
            match => decimal.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture));

        Assert.Equal(["architect", "junior", "mid", "senior"], targets.Keys.Order());
        Assert.All(targets, target => Assert.Equal(target.Value, ReadinessRules.TargetScore(target.Key)));
    }

    [Theory]
    [InlineData(0, "no_data")]
    [InlineData(2, "not_met")]
    [InlineData(3, "met")]
    public void Interviews_counts_the_reports(int count, string state)
    {
        var row = Row(Evidence(reports: Reports(Enumerable.Repeat(8m, count).ToArray())), "interviews");

        Assert.Equal(state, row.State);
        Assert.Equal(count, row.Current);
        Assert.Equal(3, row.Target);
    }

    [Fact]
    public void Score_needs_three_reports()
    {
        var row = Row(Evidence(reports: Reports(9m, 9m)), "score");

        Assert.Equal("no_data", row.State);
        Assert.Null(row.Current);
        Assert.Equal(7.5m, row.Target);
    }

    [Fact]
    public void Score_is_the_mean_of_the_newest_three_reports()
    {
        // The oldest report is listed last and would pull the mean under the target.
        var reports = Reports(7.4m, 7.5m, 7.6m).Append(Report(1m, Base.AddDays(-1))).ToArray();

        var row = Row(Evidence(reports: reports), "score");

        Assert.Equal(("met", 7.5m), (row.State, row.Current));
    }

    [Theory]
    [InlineData("7.449999", "7.4", "not_met")]
    [InlineData("7.45", "7.5", "met")]
    [InlineData("6.25", "6.3", "not_met")]
    public void Score_rounds_to_one_decimal_away_from_zero(string overall, string current, string state)
    {
        var value = decimal.Parse(overall, CultureInfo.InvariantCulture);

        var row = Row(Evidence(reports: Reports(value, value, value)), "score");

        Assert.Equal((state, decimal.Parse(current, CultureInfo.InvariantCulture)), (row.State, row.Current!.Value));
    }

    [Fact]
    public void Coverage_below_sixty_is_not_met()
    {
        var row = Row(Evidence(evaluations: [Evaluation("a", 8)]), "coverage");

        Assert.Equal(("not_met", 50m, 60m), (row.State, row.Current!.Value, row.Target));
    }

    [Fact]
    public void Coverage_of_sixty_or_more_is_met()
    {
        var row = Row(Evidence(evaluations: [Evaluation("a", 8), Evaluation("c", 8)]), "coverage");

        Assert.Equal(("met", 70m), (row.State, row.Current!.Value));
        Assert.Null(row.Action);
    }

    [Fact]
    public void Coverage_rounds_down()
    {
        var competencies = new[] { Competency("a", 0.5999m), Competency("b", 0.4001m) };

        var row = Row(Evidence(competencies: competencies, evaluations: [Evaluation("a", 8)]), "coverage");

        Assert.Equal(("not_met", 59m), (row.State, row.Current!.Value));
    }

    [Fact]
    public void Coverage_has_no_data_without_a_scored_evaluation_of_a_profile_competency()
    {
        var row = Row(Evidence(evaluations: [Evaluation("a"), Evaluation("removed", 8)]), "coverage");

        Assert.Equal("no_data", row.State);
        Assert.Null(row.Current);
    }

    [Fact]
    public void Weak_skills_skips_a_competency_below_the_weight_limit()
    {
        var competencies = new[] { Competency("a", 0.96m), Competency("b", 0.04m) };

        var row = Row(
            Evidence(competencies: competencies, evaluations: [Evaluation("a", 8), Evaluation("b", 2)]),
            "weak_skills");

        Assert.Equal(("met", 0m, 0m), (row.State, row.Current!.Value, row.Target));
    }

    [Fact]
    public void A_mean_that_rounds_to_five_is_not_weak()
    {
        // 5 x 19 and 4 x 1 give 4.95, which rounds to 5.0.
        var evaluations = Enumerable.Range(0, 19).Select(_ => Evaluation("a", 5)).Append(Evaluation("a", 4));

        var row = Row(Evidence(evaluations: [.. evaluations]), "weak_skills");

        Assert.Equal(("met", 0m), (row.State, row.Current!.Value));
    }

    [Fact]
    public void A_mean_below_five_is_weak()
    {
        // 47 fives and 3 fours give 4.94.
        var evaluations = Enumerable.Range(0, 47).Select(_ => Evaluation("a", 5))
            .Concat(Enumerable.Range(0, 3).Select(_ => Evaluation("a", 4)));

        var row = Row(Evidence(evaluations: [.. evaluations]), "weak_skills");

        Assert.Equal(("not_met", 1m), (row.State, row.Current!.Value));
    }

    [Fact]
    public void The_score_of_an_evaluation_is_the_mean_of_its_dimensions()
    {
        var row = Row(Evidence(evaluations: [Evaluation("a", 2, 8)]), "weak_skills");

        Assert.Equal(("met", 0m), (row.State, row.Current!.Value));
    }

    [Fact]
    public void Weak_skills_has_no_data_without_a_competency_in_scope()
    {
        var row = Row(Evidence(evaluations: [Evaluation("removed", 2)]), "weak_skills");

        Assert.Equal("no_data", row.State);
        Assert.Null(row.Current);
    }

    [Theory]
    [InlineData("mid", false)]
    [InlineData("junior", true)]
    public void Behavioral_does_not_exist_when_it_does_not_apply(string level, bool behavioralApplies)
    {
        var result = ReadinessRules.Evaluate(Evidence(level, behavioralApplies));

        Assert.Equal(["interviews", "score", "coverage", "weak_skills"], result.Requirements.Select(row => row.Key));
        Assert.Equal(4, result.Total);
    }

    [Theory]
    [InlineData("mid")]
    [InlineData("senior")]
    [InlineData("architect")]
    public void Behavioral_is_the_fifth_requirement(string level)
    {
        var result = ReadinessRules.Evaluate(Evidence(level));

        Assert.Equal(
            ["interviews", "score", "coverage", "weak_skills", "behavioral"],
            result.Requirements.Select(row => row.Key));
        Assert.Equal(5, result.Total);
    }

    [Fact]
    public void Behavioral_without_a_theme_answer_has_no_data()
    {
        var row = Row(Evidence(evaluations: [Evaluation("a", 8)]), "behavioral");

        Assert.Equal(("no_data", 0m, 2m), (row.State, row.Current!.Value, row.Target));
        Assert.Null(row.ClearParts);
    }

    [Fact]
    public void Behavioral_needs_two_theme_answers()
    {
        var row = Row(Evidence(evaluations: [Theme(4, Base)]), "behavioral");

        Assert.Equal(("not_met", 1m, 4), (row.State, row.Current!.Value, row.ClearParts!.Value));
    }

    [Theory]
    [InlineData(3, "met")]
    [InlineData(2, "not_met")]
    public void Behavioral_judges_the_newest_theme_answer(int newestClear, string state)
    {
        var row = Row(
            Evidence(evaluations: [Theme(newestClear, Base.AddDays(1)), Theme(4, Base)]),
            "behavioral");

        Assert.Equal((state, newestClear), (row.State, row.ClearParts!.Value));
    }

    [Fact]
    public void On_equal_times_the_higher_sequence_is_newest()
    {
        var row = Row(Evidence(evaluations: [Theme(4, Base, 1), Theme(1, Base, 2)]), "behavioral");

        Assert.Equal(1, row.ClearParts);
    }

    [Fact]
    public void One_report_is_not_enough_evidence_even_when_other_rows_are_met()
    {
        var result = ReadinessRules.Evaluate(Evidence(
            reports: Reports(9m),
            evaluations: [Evaluation("a", 8), Evaluation("b", 8), Theme(4, Base), Theme(4, Base)]));

        Assert.Equal("not_enough_evidence", result.State);
        Assert.Equal(3, result.Met);
    }

    [Fact]
    public void Each_met_requirement_gives_all_met_without_actions()
    {
        var result = ReadinessRules.Evaluate(Evidence(
            reports: Reports(9m, 9m, 9m),
            evaluations: [Evaluation("a", 8), Evaluation("b", 8), Theme(4, Base), Theme(4, Base)]));

        Assert.Equal(("all_met", 5, 5), (result.State, result.Met, result.Total));
        Assert.All(result.Requirements, row => Assert.Null(row.Action));
    }

    [Fact]
    public void Two_reports_with_an_open_requirement_give_some_open()
    {
        var result = ReadinessRules.Evaluate(Evidence(
            reports: Reports(9m, 9m),
            evaluations: [Evaluation("a", 8), Evaluation("b", 8)]));

        Assert.Equal(("some_open", 2, 5), (result.State, result.Met, result.Total));
        Assert.All(result.Requirements.Where(row => row.State != "met"), row => Assert.NotNull(row.Action));
    }

    [Fact]
    public void The_interviews_action_is_an_interview()
    {
        Assert.Equal(new ReadinessAction("interview"), Row(Evidence(), "interviews").Action);
        Assert.Equal(new ReadinessAction("interview"), Row(Evidence(), "score").Action);
    }

    [Fact]
    public void A_low_score_practices_the_lowest_dimension_of_the_newest_reports()
    {
        var newest = Report(5m, Base.AddDays(3), Dimension("clarity", 6), Dimension("depth", 4));
        ReadinessReport[] reports =
        [
            Report(5m, Base.AddDays(1), Dimension("clarity", 4), Dimension("depth", null)),
            newest,
            Report(5m, Base.AddDays(2), Dimension("clarity", 5), Dimension("depth", 8)),
            // Outside the newest 3, so it must not change the choice.
            Report(5m, Base, Dimension("clarity", 10), Dimension("depth", 1)),
        ];

        var action = Row(Evidence(reports: reports), "score").Action;

        Assert.Equal(
            new ReadinessAction(
                "practice_dimension", DimensionKey: "clarity", DimensionName: "CLARITY",
                InterviewId: newest.InterviewId),
            action);
    }

    [Fact]
    public void Equal_dimension_means_use_the_rubric_order()
    {
        var reports = Enumerable.Range(0, 3)
            .Select(day => Report(5m, Base.AddDays(day), Dimension("depth", 4), Dimension("clarity", 4)))
            .ToArray();

        Assert.Equal("clarity", Row(Evidence(reports: reports), "score").Action!.DimensionKey);
    }

    [Fact]
    public void A_low_score_without_dimension_scores_uses_the_interviews_action() =>
        Assert.Equal(new ReadinessAction("interview"), Row(Evidence(reports: Reports(5m, 5m, 5m)), "score").Action);

    [Theory]
    [InlineData("0.2", "0.5", "b")]
    [InlineData("0.4", "0.4", "a")]
    public void Coverage_points_at_the_heaviest_competency_without_evidence(string a, string b, string expected)
    {
        var competencies = new[]
        {
            Competency("a", decimal.Parse(a, CultureInfo.InvariantCulture)),
            Competency("b", decimal.Parse(b, CultureInfo.InvariantCulture)),
            Competency("c", 0.1m),
        };

        var action = Row(Evidence(competencies: competencies, evaluations: [Evaluation("c", 8)]), "coverage").Action;

        Assert.Equal(new ReadinessAction("competency_evidence", expected, expected.ToUpperInvariant()), action);
    }

    [Theory]
    [InlineData(3, 4, "0.3", "0.5", "a")]
    [InlineData(4, 3, "0.5", "0.3", "b")]
    [InlineData(3, 3, "0.3", "0.5", "b")]
    [InlineData(3, 3, "0.4", "0.4", "a")]
    public void Weak_skills_points_at_the_lowest_mean(int a, int b, string weightA, string weightB, string expected)
    {
        var competencies = new[]
        {
            Competency("a", decimal.Parse(weightA, CultureInfo.InvariantCulture)),
            Competency("b", decimal.Parse(weightB, CultureInfo.InvariantCulture)),
        };

        var action = Row(
            Evidence(competencies: competencies, evaluations: [Evaluation("a", a), Evaluation("b", b)]),
            "weak_skills").Action;

        Assert.Equal(new ReadinessAction("competency_practice", expected, expected.ToUpperInvariant()), action);
    }

    [Fact]
    public void Weak_skills_without_data_points_at_the_heaviest_competency()
    {
        var action = Row(Evidence(), "weak_skills").Action;

        Assert.Equal(new ReadinessAction("competency_practice", "a", "A"), action);
    }

    [Fact]
    public void The_behavioral_action_is_a_longer_interview() =>
        Assert.Equal(new ReadinessAction("behavioral_interview"), Row(Evidence(), "behavioral").Action);

    private static ReadinessRequirement Row(ReadinessEvidence evidence, string key) =>
        ReadinessRules.Evaluate(evidence).Requirements.Single(row => row.Key == key);

    private static ReadinessEvidence Evidence(
        string level = "senior",
        bool behavioralApplies = true,
        ReadinessCompetency[]? competencies = null,
        ReadinessReport[]? reports = null,
        ReadinessEvaluation[]? evaluations = null) =>
        new(
            level,
            behavioralApplies,
            competencies ?? [Competency("a", 0.5m), Competency("b", 0.3m), Competency("c", 0.2m)],
            ["clarity", "depth"],
            reports ?? [],
            evaluations ?? []);

    private static ReadinessCompetency Competency(string key, decimal weight) =>
        new(key, key.ToUpperInvariant(), weight);

    private static ReadinessReport[] Reports(params decimal[] overalls) =>
        [.. overalls.Select((overall, index) => Report(overall, Base.AddDays(index)))];

    private static ReadinessReport Report(
        decimal overall, DateTimeOffset endedAt, params ReadinessDimension[] dimensions) =>
        new(Guid.NewGuid(), endedAt, overall, dimensions);

    private static ReadinessDimension Dimension(string key, int? score) => new(key, key.ToUpperInvariant(), score);

    private static ReadinessEvaluation Evaluation(string competencyKey, params int[] scores) =>
        new(competencyKey, scores, null, Base, 1);

    private static ReadinessEvaluation Theme(int clearParts, DateTimeOffset time, int sequence = 1) =>
        new("behavioral.conflict", [7], clearParts, time, sequence);
}
