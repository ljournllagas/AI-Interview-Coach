using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.UnitTests.Interviews;

public sealed class ReportValidationTests
{
    private static readonly Guid FirstTurnId = Guid.NewGuid();

    private static readonly Guid SecondTurnId = Guid.NewGuid();

    [Fact]
    public void Dimension_display_name_and_weight_come_from_the_rubric()
    {
        var report = Normalize(Model([Dimension("technical_accuracy", 8m, "A measurable claim.", "Model Name", 9m)]));

        var dimension = report!.Dimensions[0];
        Assert.Equal("technical_accuracy", dimension.Key);
        Assert.Equal("Technical Accuracy", dimension.DisplayName);
        Assert.Equal(0.5m, dimension.Weight);
        Assert.Equal(8, dimension.Score);
        Assert.True(dimension.Assessed);
        Assert.Equal("A measurable claim.", dimension.Evidence);
    }

    [Theory]
    [InlineData(null, "evidence")]
    [InlineData(8, "")]
    [InlineData(8, "   ")]
    public void A_non_numeric_score_or_blank_evidence_is_unassessed(int? score, string? evidence)
    {
        var report = Normalize(Model(
        [
            Dimension("technical_accuracy", score, evidence),
            Dimension("depth_of_knowledge", 5m, "A trade-off."),
        ]));

        var dimension = report!.Dimensions[0];
        Assert.Null(dimension.Score);
        Assert.False(dimension.Assessed);
    }

    [Fact]
    public void An_omitted_rubric_dimension_is_added_unassessed()
    {
        var report = Normalize(Model([Dimension("technical_accuracy", 8m, "A measurable claim.")]));

        Assert.Equal(2, report!.Dimensions.Count);
        var omitted = report.Dimensions[1];
        Assert.Equal("depth_of_knowledge", omitted.Key);
        Assert.Null(omitted.Score);
        Assert.False(omitted.Assessed);
        Assert.Equal(0.5m, omitted.Weight);
    }

    [Fact]
    public void Unknown_dimension_keys_are_dropped()
    {
        var report = Normalize(Model(
        [
            Dimension("technical_accuracy", 8m, "A measurable claim."),
            Dimension("made_up_key", 9m, "A measurable claim."),
        ]));

        Assert.DoesNotContain(report!.Dimensions, dimension => dimension.Key == "made_up_key");
        Assert.Equal(2, report.Dimensions.Count);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(11, 10)]
    [InlineData(7, 7)]
    public void Scores_are_clamped_to_one_to_ten(int score, int expected)
    {
        var report = Normalize(Model(
            [Dimension("technical_accuracy", score, "A measurable claim.")]));

        Assert.Equal(expected, report!.Dimensions[0].Score);
    }

    [Fact]
    public void Overall_renormalises_assessed_weights_and_rounds_to_one_decimal()
    {
        var report = Normalize(Model(
        [
            Dimension("technical_accuracy", 8m, "A measurable claim."),
            Dimension("depth_of_knowledge", 5m, "A trade-off."),
        ]));

        Assert.Equal(6.5m, report!.Overall);
    }

    [Fact]
    public void Overall_ignores_unassessed_dimensions_and_the_model_overall()
    {
        var report = Normalize(Model(
            [Dimension("technical_accuracy", 8m, "A measurable claim.")],
            overall: 1m));

        Assert.Equal(8.0m, report!.Overall);
    }

    [Fact]
    public void No_assessed_dimension_fails_the_report()
    {
        Assert.Null(Normalize(Model(
        [
            Dimension("technical_accuracy", null, "A measurable claim."),
            Dimension("depth_of_knowledge", 5m, "  "),
        ])));
    }

    [Fact]
    public void Assessed_level_is_the_starting_level_unless_the_target_is_ai_assessed()
    {
        var fixedLevel = Normalize(Model([Dimension("technical_accuracy", 8m, "A measurable claim.")]),
            targetLevel: InterviewTargetLevels.Mid,
            startingLevel: InterviewTargetLevels.Junior);
        Assert.Equal(InterviewTargetLevels.Junior, fixedLevel!.AssessedLevel);

        var assessed = Normalize(Model(
            [Dimension("technical_accuracy", 8m, "A measurable claim.")],
            assessedLevel: InterviewTargetLevels.Senior),
            targetLevel: InterviewTargetLevels.AiAssessed,
            startingLevel: InterviewTargetLevels.Mid);
        Assert.Equal(InterviewTargetLevels.Senior, assessed!.AssessedLevel);

        var invalid = Normalize(Model(
            [Dimension("technical_accuracy", 8m, "A measurable claim.")],
            assessedLevel: "banana"),
            targetLevel: InterviewTargetLevels.AiAssessed,
            startingLevel: InterviewTargetLevels.Mid);
        Assert.Equal(InterviewTargetLevels.Mid, invalid!.AssessedLevel);
    }

    [Fact]
    public void Coverage_is_derived_from_the_plan_and_answered_turns()
    {
        var report = Normalize(
            Model([Dimension("technical_accuracy", 8m, "A measurable claim.")]),
            plan: Plan("a", "b"),
            turns: [new ReportTurnEvidence(1, "a", Answered: true)]);

        Assert.Equal(new[] { "a" }, report!.Coverage.CoveredCompetencies);
        Assert.Equal(new[] { "b" }, report.Coverage.MissedCompetencies);
        Assert.True(ReportValidation.IsPartial(report!));
    }

    [Fact]
    public void An_unassessed_dimension_makes_coverage_partial()
    {
        var report = Normalize(
            Model([Dimension("technical_accuracy", 8m, "A measurable claim.")]),
            plan: Plan("a", "b"),
            turns:
            [
                new ReportTurnEvidence(1, "a", Answered: true),
                new ReportTurnEvidence(2, "b", Answered: true),
            ]);

        Assert.Empty(report!.Coverage.MissedCompetencies);
        Assert.True(ReportValidation.IsPartial(report!));
    }

    [Fact]
    public void A_fully_assessed_and_covered_report_is_not_partial()
    {
        var report = Normalize(
            Model(
            [
                Dimension("technical_accuracy", 8m, "A measurable claim."),
                Dimension("depth_of_knowledge", 7m, "A trade-off."),
            ]),
            plan: Plan("a"),
            turns: [new ReportTurnEvidence(1, "a", Answered: true)]);

        Assert.False(ReportValidation.IsPartial(report!));
    }

    [Fact]
    public void Improved_answers_are_derived_from_the_evaluations()
    {
        var report = Normalize(
            Model([Dimension("technical_accuracy", 8m, "A measurable claim.")]),
            evaluations:
            [
                Evaluation(FirstTurnId, "better first"),
                Evaluation(SecondTurnId, "better second"),
            ]);

        Assert.Equal(
            new[] { FirstTurnId, SecondTurnId },
            report!.ImprovedAnswers.Select(answer => answer.TurnId));
        Assert.Equal(
            new[] { "better first", "better second" },
            report.ImprovedAnswers.Select(answer => answer.Example));
    }

    [Fact]
    public void Missing_text_fields_fall_back_to_empty()
    {
        var report = Normalize(new ReportModel(
            null,
            null,
            [Dimension("technical_accuracy", 8m, "A measurable claim.")],
            Strengths: null,
            Weaknesses: null,
            RecommendedPractice: null,
            Coverage: null));

        Assert.Empty(report!.Strengths);
        Assert.Empty(report.Weaknesses);
        Assert.Equal(string.Empty, report.RecommendedPractice);
    }

    [Fact]
    public void Recommendations_are_normalized_with_plan_and_mapped_skills()
    {
        var report = Normalize(
            Model(
                [Dimension("technical_accuracy", 8m, "A measurable claim.")],
                recommendations:
                [
                    new ReportRecommendationModel(
                        " a ", " skill-a ", "  Practice async  ", "  Write an async method.  ", "  Improves fluency.  "),
                ]),
            plan: Plan("a", "b"));

        var recommendation = Assert.Single(report!.Recommendations);
        Assert.Equal("a", recommendation.CompetencyKey);
        Assert.Equal("skill-a", recommendation.SkillKey);
        Assert.Equal("Practice async", recommendation.Title);
        Assert.Equal("Write an async method.", recommendation.Activity);
        Assert.Equal("Improves fluency.", recommendation.Rationale);
    }

    [Fact]
    public void Unplanned_competencies_and_blank_fields_are_dropped()
    {
        var report = Normalize(
            Model(
                [Dimension("technical_accuracy", 8m, "A measurable claim.")],
                recommendations:
                [
                    new ReportRecommendationModel("unknown", null, "Title", "Activity", "Rationale"),
                    new ReportRecommendationModel("a", null, "   ", "Activity", "Rationale"),
                    new ReportRecommendationModel("a", null, "Title", "", "Rationale"),
                    new ReportRecommendationModel("a", null, "Title", "Activity", "   "),
                    new ReportRecommendationModel("a", null, "Valid", "Activity", "Rationale"),
                ]),
            plan: Plan("a", "b"));

        var recommendation = Assert.Single(report!.Recommendations);
        Assert.Equal("Valid", recommendation.Title);
    }

    [Fact]
    public void Unlisted_or_wrongly_mapped_skill_keys_become_null()
    {
        var report = Normalize(
            Model(
                [Dimension("technical_accuracy", 8m, "A measurable claim.")],
                recommendations:
                [
                    new ReportRecommendationModel("a", "unknown-skill", "One", "Activity", "Rationale"),
                    new ReportRecommendationModel("a", "skill-b", "Two", "Activity", "Rationale"),
                    new ReportRecommendationModel("b", null, "Three", "Activity", "Rationale"),
                ]),
            plan: Plan("a", "b"));

        Assert.Equal(3, report!.Recommendations.Count);
        Assert.Null(report.Recommendations[0].SkillKey);
        Assert.Null(report.Recommendations[1].SkillKey);
        Assert.Null(report.Recommendations[2].SkillKey);
    }

    [Fact]
    public void Recommendation_text_is_truncated_to_limit_minus_one_plus_ellipsis()
    {
        var report = Normalize(
            Model(
                [Dimension("technical_accuracy", 8m, "A measurable claim.")],
                recommendations:
                [
                    new ReportRecommendationModel(
                        "a",
                        null,
                        new string('t', 161),
                        new string('c', 1001),
                        new string('r', 501)),
                ]),
            plan: Plan("a"));

        var recommendation = Assert.Single(report!.Recommendations);
        Assert.Equal(160, recommendation.Title.Length);
        Assert.EndsWith("…", recommendation.Title);
        Assert.Equal(1000, recommendation.Activity.Length);
        Assert.EndsWith("…", recommendation.Activity);
        Assert.Equal(500, recommendation.Rationale.Length);
        Assert.EndsWith("…", recommendation.Rationale);
    }

    [Fact]
    public void Duplicate_recommendations_keep_the_first_and_at_most_five_are_kept()
    {
        var recommendations = new List<ReportRecommendationModel>
        {
            new("a", "skill-a", "Repeat", "First activity", "First rationale"),
            new("a", "skill-a", " repeat ", "Second activity", "Second rationale"),
        };
        for (var index = 0; index < 7; index++)
        {
            recommendations.Add(new ReportRecommendationModel(
                "a", null, $"Title {index}", "Activity", "Rationale"));
        }

        var report = Normalize(
            Model([Dimension("technical_accuracy", 8m, "A measurable claim.")], recommendations: recommendations),
            plan: Plan("a"));

        Assert.Equal(5, report!.Recommendations.Count);
        Assert.Equal("First activity", report.Recommendations[0].Activity);
        Assert.Equal("Title 0", report.Recommendations[1].Title);
        Assert.Equal("Title 3", report.Recommendations[4].Title);
    }

    private static ReportDocument? Normalize(
        ReportModel model,
        InterviewPlan? plan = null,
        IReadOnlyList<ReportTurnEvidence>? turns = null,
        IReadOnlyList<EvaluationView>? evaluations = null,
        string targetLevel = InterviewTargetLevels.Mid,
        string startingLevel = InterviewTargetLevels.Mid,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? competencySkillKeys = null) =>
        ReportValidation.Normalize(
            model,
            Rubric(),
            plan ?? Plan("a"),
            turns ?? [],
            evaluations ?? [],
            targetLevel,
            startingLevel,
            competencySkillKeys ?? new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["a"] = ["skill-a"],
                ["b"] = ["skill-b"],
            });

    private static InterviewPlan Plan(params string[] competencyKeys) => new(
        "dotnet-backend-engineer",
        1,
        "1",
        InterviewTargetLevels.Mid,
        InterviewTargetLevels.Mid,
        27,
        3,
        2,
        InterviewPlanner.PromptVersion,
        "test-reasoning",
        new Dictionary<string, decimal>(StringComparer.Ordinal) { ["concept"] = 1m },
        new PlanDifficulty(InterviewTargetLevels.Junior, InterviewTargetLevels.Senior),
        new AdaptationRules(3, 2),
        competencyKeys
            .Select(key => new PlanCompetency(key, key, 0.5m, 10, 2, InterviewTargetLevels.Mid, string.Empty, []))
            .ToList());

    private static ReportModel Model(
        IReadOnlyList<ReportDimensionModel> dimensions,
        decimal? overall = null,
        string? assessedLevel = null,
        IReadOnlyList<ReportRecommendationModel>? recommendations = null) =>
        new(overall, assessedLevel, dimensions, ["a strength"], ["a weakness"], "Practice more.", null, recommendations);

    private static ReportDimensionModel Dimension(
        string key,
        decimal? score,
        string? evidence,
        string displayName = "Model Name",
        decimal? weight = 0.9m) =>
        new(key, displayName, score, true, weight, evidence);

    private static EvaluationView Evaluation(Guid turnId, string improvedAnswer) =>
        new(
            turnId,
            InterviewTargetLevels.Mid,
            "a",
            [new EvaluationDimension("technical_accuracy", "Technical Accuracy", 7, true, "Evidence.")],
            [],
            [],
            improvedAnswer,
            EvaluationDirective.None);

    private static RubricSnapshot Rubric() => new(
        "1",
        [
            new RubricDimension(
                "technical_accuracy",
                "Technical Accuracy",
                0.5m,
                "A checkable technical claim.",
                new Dictionary<string, string> { ["1-2"] = "Wrong." }),
            new RubricDimension(
                "depth_of_knowledge",
                "Depth of Knowledge",
                0.5m,
                "A why or a trade-off.",
                new Dictionary<string, string>()),
        ],
        new HashSet<string>(["a", "b"], StringComparer.Ordinal));
}
