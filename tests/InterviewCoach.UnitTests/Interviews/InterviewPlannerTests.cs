using System.Text.Json;
using System.Text.Json.Nodes;
using InterviewCoach.Application.Interviews;

namespace InterviewCoach.UnitTests.Interviews;

public sealed class InterviewPlannerTests
{
    private const string Reasoner = "gemini-3-pro-preview";

    private static readonly Dictionary<string, IReadOnlyDictionary<string, decimal>> Blueprint = new(StringComparer.Ordinal)
    {
        ["junior"] = new Dictionary<string, decimal>(StringComparer.Ordinal)
        {
            ["concept"] = 0.6m,
            ["scenarioDesign"] = 0.4m,
        },
        ["mid"] = new Dictionary<string, decimal>(StringComparer.Ordinal)
        {
            ["concept"] = 0.5m,
            ["diagnoseDebug"] = 0.5m,
        },
        ["senior"] = new Dictionary<string, decimal>(StringComparer.Ordinal)
        {
            ["scenarioDesign"] = 0.75m,
            ["codeReading"] = 0.25m,
        },
        ["architect"] = new Dictionary<string, decimal>(StringComparer.Ordinal)
        {
            ["codeReading"] = 1m,
        },
    };

    private static readonly IReadOnlyDictionary<string, string> Expectations = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["junior"] = "junior text",
        ["mid"] = "mid text",
        ["senior"] = "senior text",
        ["architect"] = "architect text",
    };

    private readonly InterviewPlanner _planner = new();

    [Fact]
    public void Subset_keeps_five_of_six_least_recent_first()
    {
        var competencies = Enumerable.Range(0, 6).Select(index => Competency($"c{index}", 0.1m, index)).ToList();
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var priorTurns = Enumerable.Range(0, 6)
            .Select(index => new PriorTurnEvidence($"c{index}", start.AddHours(index)))
            .ToList();

        var plan = _planner.Build(Input(competencies, targetLevel: "junior", priorTurns: priorTurns));

        Assert.Equal(27, plan.ActiveMinutes);
        Assert.Equal(new[] { "c0", "c1", "c2", "c3", "c4" }, plan.Competencies.Select(competency => competency.Key));
    }

    [Fact]
    public void Never_answered_competency_comes_before_the_oldest_evidence()
    {
        var competencies = new[]
        {
            Competency("c0", 0.1m, 0),
            Competency("c1", 0.1m, 1),
            Competency("c2", 0.1m, 2),
        };
        var priorTurns = new[]
        {
            new PriorTurnEvidence("c1", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)),
            new PriorTurnEvidence("c2", new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero)),
        };

        var plan = _planner.Build(Input(competencies, duration: 15, priorTurns: priorTurns));

        Assert.Equal(12, plan.ActiveMinutes);
        Assert.Equal(new[] { "c0", "c1" }, plan.Competencies.Select(competency => competency.Key));
    }

    [Fact]
    public void Subset_ties_break_by_weight_then_profile_order()
    {
        var competencies = new[]
        {
            Competency("c0", 0.3m, 0),
            Competency("c1", 0.3m, 1),
            Competency("c2", 0.1m, 2),
        };

        var plan = _planner.Build(Input(competencies, duration: 15));

        Assert.Equal(new[] { "c0", "c1" }, plan.Competencies.Select(competency => competency.Key));
    }

    [Fact]
    public void Weights_are_normalised_to_one()
    {
        var competencies = Enumerable.Range(0, 5)
            .Select(index => Competency($"c{index}", 0.17m + (index * 0.03m), index))
            .ToList();

        var plan = _planner.Build(Input(competencies));

        var sum = plan.Competencies.Sum(competency => competency.Weight);
        Assert.InRange(sum, 1m - 0.000001m, 1m + 0.000001m);
        Assert.All(plan.Competencies, competency => Assert.True(competency.Weight > 0m));
    }

    [Fact]
    public void Job_description_boost_uses_at_most_two_required_and_two_nice_to_have_keys()
    {
        var requiredPlan = _planner.Build(Input(
            [
                Competency("a", 0.5m, 0, ["s1", "s2", "s3"]),
                Competency("b", 0.5m, 1),
            ],
            jobSignals: new JobDescriptionSignals("Engineer", ["s1", "s2", "s3", "s3"], ["unmapped"])));
        var nicePlan = _planner.Build(Input(
            [
                Competency("a", 0.5m, 0, ["s1", "s2", "s3"]),
                Competency("b", 0.5m, 1),
            ],
            jobSignals: new JobDescriptionSignals("Engineer", ["s1"], ["s2", "s3", "unmapped"])));

        Assert.Equal(1.5625m, Math.Round(requiredPlan.Competencies[0].Weight / requiredPlan.Competencies[1].Weight, 5));
        Assert.Equal(1.5125m, Math.Round(nicePlan.Competencies[0].Weight / nicePlan.Competencies[1].Weight, 5));
    }

    [Fact]
    public void Job_description_boost_is_clamped_at_one_point_seven()
    {
        var plan = _planner.Build(Input(
            [
                Competency("a", 0.5m, 0, ["s1", "s2", "s3", "s4"]),
                Competency("b", 0.5m, 1),
            ],
            jobSignals: new JobDescriptionSignals("Engineer", ["s1", "s2"], ["s3", "s4"])));

        Assert.Equal(1.7m, Math.Round(plan.Competencies[0].Weight / plan.Competencies[1].Weight, 5));
    }

    [Fact]
    public void A_key_in_both_job_description_lists_counts_only_as_required()
    {
        var plan = _planner.Build(Input(
            [
                Competency("a", 0.5m, 0, ["s1", "s2"]),
                Competency("b", 0.5m, 1),
            ],
            jobSignals: new JobDescriptionSignals("Engineer", ["s1"], ["s1", "s2"])));

        Assert.Equal(1.375m, Math.Round(plan.Competencies[0].Weight / plan.Competencies[1].Weight, 5));
    }

    [Fact]
    public void Null_job_description_skill_keys_are_ignored()
    {
        var plan = _planner.Build(Input(
            [
                Competency("a", 0.5m, 0, ["s1"]),
                Competency("b", 0.5m, 1),
            ],
            jobSignals: new JobDescriptionSignals(
                "Engineer",
                new List<string> { null!, "s1" },
                new List<string> { null! })));

        Assert.Equal(1.25m, Math.Round(plan.Competencies[0].Weight / plan.Competencies[1].Weight, 5));
    }

    [Fact]
    public void Minutes_sum_to_active_minutes_with_the_one_minute_floor()
    {
        var plan = _planner.Build(Input(
            [
                Competency("c0", 0.5m, 0),
                Competency("c1", 0.3m, 1),
                Competency("c2", 0.2m, 2),
            ],
            targetLevel: "junior"));

        Assert.Equal(27, plan.Competencies.Sum(competency => competency.Minutes));
        Assert.Equal(new[] { 13, 8, 6 }, plan.Competencies.Select(competency => competency.Minutes));
        Assert.Equal(new[] { 4, 3, 2 }, plan.Competencies.Select(competency => competency.TargetTurns));
    }

    [Fact]
    public void Small_weight_still_gets_one_minute()
    {
        var plan = _planner.Build(Input(
            [
                Competency("big", 0.98m, 0),
                Competency("small", 0.02m, 1),
            ],
            targetLevel: "junior"));

        Assert.Equal(new[] { 26, 1 }, plan.Competencies.Select(competency => competency.Minutes));
        Assert.Equal(new[] { 9, 1 }, plan.Competencies.Select(competency => competency.TargetTurns));
    }

    [Fact]
    public void Ai_assessed_starts_mid_with_the_full_difficulty_range()
    {
        var plan = _planner.Build(Input([Competency("c0", 1m, 0)], targetLevel: "ai_assessed"));

        Assert.Equal("ai_assessed", plan.TargetLevel);
        Assert.Equal("mid", plan.StartingLevel);
        Assert.Equal(new PlanDifficulty("junior", "architect"), plan.Difficulty);
        Assert.Equal(new[] { "concept", "diagnoseDebug" }, plan.QuestionTypeMix.Keys);
        Assert.Equal("mid", plan.Competencies[0].TargetLevel);
        Assert.Equal("mid text", plan.Competencies[0].Objective);
    }

    [Fact]
    public void Senior_uses_the_senior_blueprint_and_one_step_difficulty()
    {
        var plan = _planner.Build(Input([Competency("c0", 1m, 0)], targetLevel: "senior"));

        Assert.Equal("senior", plan.StartingLevel);
        Assert.Equal(new PlanDifficulty("mid", "architect"), plan.Difficulty);
        Assert.Equal(new[] { "scenarioDesign", "codeReading" }, plan.QuestionTypeMix.Keys);
        Assert.Equal("senior text", plan.Competencies[0].Objective);
    }

    [Fact]
    public void Selection_order_can_differ_from_profile_order_but_output_is_profile_ordered()
    {
        var competencies = new[]
        {
            Competency("c0", 0.5m, 0),
            Competency("c1", 0.3m, 2),
            Competency("c2", 0.2m, 1),
        };
        var priorTurns = new[]
        {
            new PriorTurnEvidence("c1", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)),
            new PriorTurnEvidence("c2", new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero)),
            new PriorTurnEvidence("c0", new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero)),
        };

        var plan = _planner.Build(Input(competencies, duration: 15, priorTurns: priorTurns));

        Assert.Equal(new[] { "c2", "c1" }, plan.Competencies.Select(competency => competency.Key));
    }

    [Fact]
    public void Serialised_plan_carries_profile_version_rubric_and_seeds()
    {
        var plan = _planner.Build(Input([Competency("c0", 1m, 0)]));

        var root = JsonNode.Parse(_planner.Serialize(plan))!;

        Assert.Equal(2, root["profileVersion"]!.GetValue<int>());
        Assert.Equal("r1", root["rubricVersion"]!.GetValue<string>());
        Assert.Equal("c0 seed", root["competencies"]![0]!["scenarioSeeds"]![0]!.GetValue<string>());
    }

    [Fact]
    public void A_design_round_plan_holds_the_shares_stages_and_problem_id_only()
    {
        var problem = new DesignProblem(
            "order-intake", "Title", ["mid"], "Goal", "Context", ["A secret constraint"], "c1", ["c2", "c0"],
            [], [], "reviewed");
        var competencies = new[] { Competency("c0", 0.2m, 0), Competency("c1", 0.1m, 1), Competency("c2", 0.7m, 2) };

        var plan = _planner.BuildDesignRound(Input(competencies, duration: 45), problem);

        Assert.Equal(["c1", "c2", "c0"], plan.Competencies.Select(competency => competency.Key));
        Assert.Equal([0.5m, 0.25m, 0.25m], plan.Competencies.Select(competency => competency.Weight));
        Assert.Equal(42, plan.Competencies.Sum(competency => competency.Minutes));
        Assert.Equal("c1 seed", plan.Competencies[0].ScenarioSeeds[0]);
        Assert.Equal(new Dictionary<string, decimal> { ["scenarioDesign"] = 1m }, plan.QuestionTypeMix);
        Assert.Empty(plan.BehavioralThemes);
        Assert.Equal("design_round", plan.Format);
        Assert.Equal("order-intake", plan.DesignProblemId);
        Assert.Equal(
            [("requirements", 12), ("high_level", 25), ("deep_dive", 33), ("failure", 20), ("summary", 10)],
            plan.Stages!.Select(stage => (stage.Key, stage.Percent)));
        Assert.DoesNotContain("secret", _planner.Serialize(plan), StringComparison.Ordinal);
    }

    [Fact]
    public void A_standard_plan_has_no_design_field()
    {
        var root = JsonNode.Parse(_planner.Serialize(_planner.Build(Input([Competency("c0", 1m, 0)]))))!.AsObject();

        Assert.False(root.ContainsKey("format"));
        Assert.False(root.ContainsKey("designProblemId"));
        Assert.False(root.ContainsKey("stages"));
    }

    [Fact]
    public void Unknown_target_level_is_rejected()
    {
        Assert.Throws<ArgumentException>(() =>
            _planner.Build(Input([Competency("c0", 1m, 0)], targetLevel: "staff")));
    }

    [Fact]
    public void Adaptation_rules_are_present_in_the_serialised_json()
    {
        var plan = _planner.Build(Input([Competency("c0", 1m, 0)]));

        var root = JsonNode.Parse(_planner.Serialize(plan))!;

        Assert.Equal(3, root["wrapUpMinutes"]!.GetValue<int>());
        Assert.Equal(2, root["followUpCapPerCompetency"]!.GetValue<int>());
        Assert.Equal(3, root["adaptationRules"]!["wrapUpMinutes"]!.GetValue<int>());
        Assert.Equal(2, root["adaptationRules"]!["followUpCapPerCompetency"]!.GetValue<int>());
    }

    [Fact]
    public void Parse_round_trips_through_re_serialised_json()
    {
        var plan = _planner.Build(Input(
            [
                Competency("c0", 0.6m, 0),
                Competency("c1", 0.4m, 1),
            ]));

        var json = _planner.Serialize(plan);
        var parsed = _planner.Parse(json);

        Assert.Equal(json, _planner.Serialize(parsed));
        Assert.Equal("mid", parsed.StartingLevel);
        Assert.Equal("c0", parsed.Competencies[0].Key);
        Assert.Equal(new AdaptationRules(3, 2), parsed.AdaptationRules);
    }

    [Fact]
    public void Parse_rejects_invalid_json()
    {
        Assert.Throws<JsonException>(() => _planner.Parse("{"));
    }

    [Fact]
    public void The_same_input_always_produces_the_same_json()
    {
        var input = Input(
            [
                Competency("c0", 0.6m, 0, ["s1"]),
                Competency("c1", 0.4m, 1),
            ],
            jobSignals: new JobDescriptionSignals("Engineer", ["s1"], []),
            priorTurns: [new PriorTurnEvidence("c0", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero))]);

        var first = _planner.Serialize(_planner.Build(input));
        var second = _planner.Serialize(_planner.Build(input));

        Assert.Equal(first, second);
    }

    [Fact]
    public void Serialised_json_is_camel_case_with_prompt_and_model_ids()
    {
        var plan = _planner.Build(Input([Competency("c0", 1m, 0)]));

        var root = JsonNode.Parse(_planner.Serialize(plan))!;

        Assert.NotNull(root["profileKey"]);
        Assert.Null(root["ProfileKey"]);
        Assert.NotNull(root["competencies"]![0]!["targetTurns"]);
        Assert.Null(root["competencies"]![0]!["TargetTurns"]);
        Assert.Equal(InterviewPlanner.PromptVersion, root["promptVersion"]!.GetValue<string>());
        Assert.Equal(Reasoner, root["modelId"]!.GetValue<string>());
    }

    [Fact]
    public void Build_rejects_an_empty_competency_list()
    {
        Assert.Throws<ArgumentException>(() => _planner.Build(Input([])));
    }

    [Fact]
    public void Next_competency_uses_the_largest_remaining_target_turns()
    {
        var plan = SchedulingPlan(("a", 0.2m, 3), ("b", 0.5m, 2), ("c", 0.3m, 2));
        var turns = new[] { new PlanTurnEvidence("b", false), new PlanTurnEvidence("c", false) };

        Assert.Equal("a", _planner.NextCompetency(plan, turns));
    }

    [Fact]
    public void Next_competency_ties_break_by_weight_then_plan_order()
    {
        var byWeight = SchedulingPlan(("a", 0.2m, 2), ("b", 0.5m, 2), ("c", 0.3m, 2));
        var byOrder = SchedulingPlan(("a", 0.4m, 2), ("b", 0.4m, 2), ("c", 0.2m, 2));

        Assert.Equal("b", _planner.NextCompetency(byWeight, []));
        Assert.Equal("a", _planner.NextCompetency(byOrder, []));
    }

    [Fact]
    public void Next_competency_switches_to_fewest_primary_turns_after_targets_are_met()
    {
        var plan = SchedulingPlan(("a", 0.5m, 1), ("b", 0.3m, 1), ("c", 0.2m, 1));
        var turns = new[]
        {
            new PlanTurnEvidence("a", false),
            new PlanTurnEvidence("a", false),
            new PlanTurnEvidence("b", false),
            new PlanTurnEvidence("c", false),
        };

        Assert.Equal("b", _planner.NextCompetency(plan, turns));
    }

    [Fact]
    public void Next_competency_ignores_follow_up_turns()
    {
        var plan = SchedulingPlan(("a", 0.4m, 4), ("b", 0.6m, 2));
        var turns = new[]
        {
            new PlanTurnEvidence("a", false),
            new PlanTurnEvidence("a", true),
            new PlanTurnEvidence("a", true),
        };

        Assert.Equal("a", _planner.NextCompetency(plan, turns));
    }

    [Fact]
    public void Next_competency_honours_an_in_plan_topic_directive_with_turns_left()
    {
        var plan = SchedulingPlan(("a", 0.9m, 4), ("b", 0.5m, 3));
        var turns = new[] { new PlanTurnEvidence("a", false) };
        var directive = new EvaluationDirective(EvaluationDirectiveTypes.Topic, "b", "a private note");

        Assert.Equal("a", _planner.NextCompetency(plan, turns));
        Assert.Equal("b", _planner.NextCompetency(plan, turns, directive));
    }

    [Fact]
    public void A_topic_directive_outside_the_plan_or_past_its_target_does_not_change_the_choice()
    {
        var plan = SchedulingPlan(("a", 0.9m, 4), ("b", 0.5m, 1));
        var turns = new[] { new PlanTurnEvidence("b", false) };
        var unknown = new EvaluationDirective(EvaluationDirectiveTypes.Topic, "zzz", null);
        var exhausted = new EvaluationDirective(EvaluationDirectiveTypes.Topic, "b", null);

        Assert.Equal("a", _planner.NextCompetency(plan, turns, unknown));
        Assert.Equal("a", _planner.NextCompetency(plan, turns, exhausted));
    }

    [Fact]
    public void A_difficulty_directive_shifts_both_bounds_one_step_and_clamps()
    {
        var mid = _planner.Build(Input([Competency("c0", 1m, 0)]));
        var architect = _planner.Build(Input([Competency("c0", 1m, 0)], targetLevel: "architect"));

        Assert.Equal(new PlanDifficulty("junior", "senior"), mid.Difficulty);
        Assert.Equal(new PlanDifficulty("mid", "architect"), InterviewPlanner.EffectiveDifficulty(mid, Difficulty()));
        Assert.Equal(
            new PlanDifficulty("architect", "architect"),
            InterviewPlanner.EffectiveDifficulty(architect, Difficulty()));
    }

    [Fact]
    public void A_difficulty_directive_leaves_ai_assessed_and_none_unchanged()
    {
        var aiAssessed = _planner.Build(Input([Competency("c0", 1m, 0)], targetLevel: "ai_assessed"));
        var mid = _planner.Build(Input([Competency("c0", 1m, 0)]));

        Assert.Equal(aiAssessed.Difficulty, InterviewPlanner.EffectiveDifficulty(aiAssessed, Difficulty()));
        Assert.Equal(mid.Difficulty, InterviewPlanner.EffectiveDifficulty(mid, EvaluationDirective.None));
    }

    [Fact]
    public void The_turn_template_is_prompt_version_seven()
    {
        Assert.Equal("interview-turn-8", InterviewPlanner.PromptVersion);
    }

    [Theory]
    [InlineData("junior", 45, 0)]
    [InlineData("mid", 15, 0)]
    [InlineData("mid", 30, 1)]
    [InlineData("mid", 60, 1)]
    [InlineData("senior", 30, 1)]
    [InlineData("senior", 45, 2)]
    [InlineData("architect", 45, 2)]
    [InlineData("ai_assessed", 45, 1)]
    public void The_theme_count_follows_the_starting_level_and_duration(string level, int duration, int expected)
    {
        var plan = _planner.Build(Input([Competency("c0", 1m, 0)], targetLevel: level, duration: duration));

        Assert.Equal(expected, plan.BehavioralThemes.Count);
    }

    [Fact]
    public void A_profile_with_a_behavioral_share_gets_no_themes()
    {
        var blueprint = new Dictionary<string, IReadOnlyDictionary<string, decimal>>(StringComparer.Ordinal)
        {
            ["mid"] = new Dictionary<string, decimal>(StringComparer.Ordinal) { ["behavioral"] = 1m },
        };

        var plan = _planner.Build(Input([Competency("c0", 1m, 0)], blueprint: blueprint));

        Assert.Empty(plan.BehavioralThemes);
    }

    [Theory]
    [InlineData("mid", 30, 4, 22, 27)]
    [InlineData("senior", 45, 6, 34, 42)]
    public void Themes_and_the_opening_take_time_from_the_competencies(
        string level, int duration, int count, int minutes, int activeMinutes)
    {
        var competencies = Enumerable.Range(0, 8).Select(index => Competency($"c{index}", 0.1m, index)).ToList();

        var plan = _planner.Build(Input(competencies, targetLevel: level, duration: duration));

        Assert.Equal(count, plan.Competencies.Count);
        Assert.Equal(minutes, plan.Competencies.Sum(competency => competency.Minutes));
        Assert.Equal(activeMinutes, plan.ActiveMinutes);
    }

    [Fact]
    public void Never_answered_themes_come_first_in_list_order()
    {
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var priorTurns = new[]
        {
            new PriorTurnEvidence("behavioral.conflict", start),
            new PriorTurnEvidence("behavioral.failure", start.AddDays(1)),
        };

        var plan = _planner.Build(Input(
            [Competency("c0", 1m, 0)], targetLevel: "senior", duration: 45, priorTurns: priorTurns));

        Assert.Equal(["behavioral.ownership", "behavioral.influence"], plan.BehavioralThemes);
    }

    [Fact]
    public void The_oldest_answered_theme_comes_back_first()
    {
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var priorTurns = BehavioralThemes.All
            .Select((theme, index) => new PriorTurnEvidence(theme.Key, start.AddDays(index)))
            .ToList();

        var plan = _planner.Build(Input([Competency("c0", 1m, 0)], priorTurns: priorTurns));

        Assert.Equal("behavioral.conflict", plan.BehavioralThemes[0]);
    }

    [Fact]
    public void A_stored_plan_without_themes_reads_as_empty_and_themes_round_trip()
    {
        var plan = _planner.Build(Input([Competency("c0", 1m, 0)]));
        var json = _planner.Serialize(plan);
        var old = JsonNode.Parse(json)!.AsObject();
        Assert.True(old.Remove("behavioralThemes"));

        Assert.Empty(_planner.Parse(old.ToJsonString()).BehavioralThemes);
        Assert.Equal(plan.BehavioralThemes, _planner.Parse(json).BehavioralThemes);
        Assert.Single(plan.BehavioralThemes);
    }

    [Theory]
    [InlineData(6, "behavioral.conflict")]
    [InlineData(7, null)]
    public void One_theme_is_required_in_the_last_six_minutes(int remaining, string? expected)
    {
        Assert.Equal(expected, InterviewPlanner.RequiredTheme(Themed("behavioral.conflict"), [], remaining));
    }

    [Theory]
    [InlineData(9, "behavioral.conflict")]
    [InlineData(10, null)]
    public void Two_unasked_themes_are_required_three_minutes_earlier(int remaining, string? expected)
    {
        var plan = Themed("behavioral.conflict", "behavioral.failure");

        Assert.Equal(expected, InterviewPlanner.RequiredTheme(plan, [], remaining));
    }

    [Fact]
    public void An_asked_theme_is_not_required_again()
    {
        var turns = new[] { new PlanTurnEvidence("behavioral.conflict", false) };

        Assert.Null(InterviewPlanner.RequiredTheme(Themed("behavioral.conflict"), turns, 1));
    }

    [Fact]
    public void The_closing_question_is_due_in_wrap_up_after_a_theme()
    {
        var plan = Themed("behavioral.conflict");
        PlanTurnEvidence[] theme = [new("behavioral.conflict", false)];
        PlanTurnEvidence[] closed = [.. theme, new("behavioral.your-questions", false)];
        PlanTurnEvidence[] noTheme = [new("behavioral.introduction", false)];

        Assert.True(InterviewPlanner.ClosingDue(plan, theme, 3));
        Assert.False(InterviewPlanner.ClosingDue(plan, theme, 4));
        Assert.False(InterviewPlanner.ClosingDue(plan, noTheme, 3));
        Assert.False(InterviewPlanner.ClosingDue(plan, closed, 3));
        Assert.False(InterviewPlanner.ClosingDue(Themed(), theme, 3));
    }

    [Fact]
    public void Voice_plans_remove_code_writing_and_renormalize_the_remaining_shares()
    {
        var blueprint = new Dictionary<string, IReadOnlyDictionary<string, decimal>>(StringComparer.Ordinal)
        {
            ["mid"] = new Dictionary<string, decimal>(StringComparer.Ordinal)
            {
                ["concept"] = 0.20m,
                ["scenarioDesign"] = 0.25m,
                ["diagnoseDebug"] = 0.20m,
                ["codeReading"] = 0.15m,
                ["codeWriting"] = 0.20m,
            },
        };

        var voice = _planner.Build(Input([Competency("c0", 1m, 0)], channel: "voice", blueprint: blueprint));
        var text = _planner.Build(Input([Competency("c0", 1m, 0)], channel: "text", blueprint: blueprint));

        Assert.False(voice.QuestionTypeMix.ContainsKey("codeWriting"));
        Assert.Equal(0.25m, voice.QuestionTypeMix["concept"]);
        Assert.Equal(0.3125m, voice.QuestionTypeMix["scenarioDesign"]);
        Assert.Equal(0.25m, voice.QuestionTypeMix["diagnoseDebug"]);
        Assert.Equal(0.1875m, voice.QuestionTypeMix["codeReading"]);
        Assert.Equal(1m, voice.QuestionTypeMix.Values.Sum());
        Assert.Equal(0.20m, text.QuestionTypeMix["codeWriting"]);
        Assert.Equal(5, text.QuestionTypeMix.Count);
    }

    [Fact]
    public void Voice_plans_without_code_writing_keep_the_mix()
    {
        var plan = _planner.Build(Input([Competency("c0", 1m, 0)], channel: "voice"));

        Assert.Equal(new[] { "concept", "diagnoseDebug" }, plan.QuestionTypeMix.Keys);
        Assert.Equal(0.5m, plan.QuestionTypeMix["concept"]);
    }

    [Fact]
    public void Preferred_competency_is_included_when_it_would_be_skipped()
    {
        var plan = _planner.Build(Input(
            [Competency("low", 0.01m, 0), Competency("high", 1m, 1)],
            duration: 8,
            preferredCompetencyKey: "low"));

        Assert.Equal(["low"], plan.Competencies.Select(competency => competency.Key));
        Assert.Equal(1m, plan.Competencies.Sum(competency => competency.Weight));
    }

    [Fact]
    public void Unknown_or_blank_preferred_competency_is_ignored()
    {
        var competencies = new[] { Competency("a", 0.8m, 0), Competency("b", 0.2m, 1) };
        var baseline = _planner.Build(Input(competencies, duration: 16));
        var unknown = _planner.Build(Input(competencies, duration: 16, preferredCompetencyKey: "missing"));
        var blank = _planner.Build(Input(competencies, duration: 16, preferredCompetencyKey: "  "));

        Assert.Equal(baseline.Competencies.Select(c => c.Key), unknown.Competencies.Select(c => c.Key));
        Assert.Equal(baseline.Competencies.Select(c => c.Key), blank.Competencies.Select(c => c.Key));
        Assert.Equal(2, unknown.Competencies.Count);
    }

    private static InterviewPlan Themed(params string[] themes) =>
        SchedulingPlan(("a", 1m, 1)) with { BehavioralThemes = themes };

    private static EvaluationDirective Difficulty() =>
        new(EvaluationDirectiveTypes.Difficulty, null, null);

    private static PlanInput Input(
        IReadOnlyList<PlanCompetencySource> competencies,
        string targetLevel = "mid",
        int duration = 30,
        JobDescriptionSignals? jobSignals = null,
        IReadOnlyList<PriorTurnEvidence>? priorTurns = null,
        string channel = "text",
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, decimal>>? blueprint = null,
        string? preferredCompetencyKey = null) =>
        new(
            "dotnet-backend-engineer",
            2,
            "r1",
            targetLevel,
            competencies,
            jobSignals,
            priorTurns ?? [],
            duration,
            Reasoner,
            blueprint ?? Blueprint,
            channel,
            preferredCompetencyKey);

    private static PlanCompetencySource Competency(
        string key,
        decimal weight,
        int sortOrder,
        IReadOnlyList<string>? skillKeys = null) =>
        new(
            key,
            $"{key} name",
            weight,
            Expectations,
            [$"{key} seed"],
            skillKeys ?? [],
            sortOrder);

    private static InterviewPlan SchedulingPlan(params (string Key, decimal Weight, int TargetTurns)[] competencies) =>
        new(
            "dotnet-backend-engineer",
            1,
            "r1",
            "mid",
            "mid",
            27,
            3,
            2,
            InterviewPlanner.PromptVersion,
            Reasoner,
            new Dictionary<string, decimal>(),
            new PlanDifficulty("junior", "architect"),
            new AdaptationRules(3, 2),
            competencies
                .Select(competency => new PlanCompetency(
                    competency.Key,
                    competency.Key,
                    competency.Weight,
                    5,
                    competency.TargetTurns,
                    "mid",
                    string.Empty,
                    []))
                .ToList());
}
