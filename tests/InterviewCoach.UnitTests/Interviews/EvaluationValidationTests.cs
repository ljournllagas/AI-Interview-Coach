using InterviewCoach.Application.Interviews;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.UnitTests.Interviews;

public sealed class EvaluationValidationTests
{
    private static readonly Guid TurnId = Guid.NewGuid();

    [Fact]
    public void Display_name_comes_from_the_rubric()
    {
        var view = Normalize(Model([Dimension("technical_accuracy", 8m, "A measurable claim.")]));

        var dimension = Assert.Single(view!.Dimensions);
        Assert.Equal("Technical Accuracy", dimension.DisplayName);
        Assert.Equal(8, dimension.Score);
        Assert.True(dimension.Assessed);
        Assert.Equal("A measurable claim.", dimension.Evidence);
    }

    [Fact]
    public void Blank_evidence_makes_a_numeric_score_unassessed()
    {
        var view = Normalize(Model([Dimension("technical_accuracy", 8m, "   ")]));

        var dimension = Assert.Single(view!.Dimensions);
        Assert.Null(dimension.Score);
        Assert.False(dimension.Assessed);
    }

    [Fact]
    public void Missing_evidence_makes_a_numeric_score_unassessed()
    {
        var view = Normalize(Model([Dimension("technical_accuracy", 8m, null)]));

        var dimension = Assert.Single(view!.Dimensions);
        Assert.Null(dimension.Score);
        Assert.False(dimension.Assessed);
    }

    [Fact]
    public void Missing_score_with_evidence_is_unassessed()
    {
        var view = Normalize(Model([Dimension("technical_accuracy", null, "A measurable claim.")]));

        var dimension = Assert.Single(view!.Dimensions);
        Assert.Null(dimension.Score);
        Assert.False(dimension.Assessed);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(11, 10)]
    [InlineData(7, 7)]
    public void Numeric_scores_are_clamped_to_one_to_ten(int score, int expected)
    {
        var view = Normalize(Model([Dimension("technical_accuracy", score, "A measurable claim.")]));

        Assert.Equal(expected, Assert.Single(view!.Dimensions).Score);
    }

    [Fact]
    public void Unknown_dimension_keys_are_dropped()
    {
        var view = Normalize(Model(
        [
            Dimension("technical_accuracy", 8m, "A measurable claim."),
            Dimension("made_up_key", 9m, "A measurable claim."),
        ]));

        Assert.Equal("technical_accuracy", Assert.Single(view!.Dimensions).Key);
    }

    [Fact]
    public void Duplicate_dimension_keys_keep_the_first()
    {
        var view = Normalize(Model(
        [
            Dimension("technical_accuracy", 8m, "first"),
            Dimension("technical_accuracy", 2m, "second"),
        ]));

        var dimension = Assert.Single(view!.Dimensions);
        Assert.Equal(8, dimension.Score);
        Assert.Equal("first", dimension.Evidence);
    }

    [Fact]
    public void No_usable_dimensions_returns_null()
    {
        Assert.Null(Normalize(Model([])));
        Assert.Null(Normalize(Model([Dimension("made_up_key", 9m, "evidence")])));
    }

    [Fact]
    public void Omitted_fragments_become_empty()
    {
        var view = Normalize(new EvaluationModel(
            [Dimension("technical_accuracy", 8m, "A measurable claim.")],
            Strengths: null,
            Weaknesses: null,
            ImprovedAnswer: null,
            Directive: null));

        Assert.Empty(view!.Strengths);
        Assert.Empty(view.Weaknesses);
        Assert.Equal(string.Empty, view.ImprovedAnswer);
    }

    [Fact]
    public void An_omitted_directive_becomes_none()
    {
        var view = Normalize(Model([Dimension("technical_accuracy", 8m, "A measurable claim.")]));

        Assert.Equal(EvaluationDirectiveTypes.None, view!.Directive.Type);
        Assert.Null(view.Directive.CompetencyKey);
        Assert.Null(view.Directive.Note);
    }

    [Fact]
    public void An_unknown_directive_type_becomes_none()
    {
        var view = Normalize(Model(
            [Dimension("technical_accuracy", 8m, "A measurable claim.")],
            new EvaluationDirectiveModel("banana", "dotnet.csharp-type-system", "note")));

        Assert.Equal(EvaluationDirectiveTypes.None, view!.Directive.Type);
    }

    [Fact]
    public void An_unknown_directive_competency_key_is_nulled()
    {
        var view = Normalize(Model(
            [Dimension("technical_accuracy", 8m, "A measurable claim.")],
            new EvaluationDirectiveModel(EvaluationDirectiveTypes.Topic, "made_up.competency", "note")));

        Assert.Equal(EvaluationDirectiveTypes.Topic, view!.Directive.Type);
        Assert.Null(view.Directive.CompetencyKey);
    }

    [Fact]
    public void A_topic_directive_never_changes_the_judged_turn_competency()
    {
        var view = Normalize(Model(
            [Dimension("technical_accuracy", 8m, "A measurable claim.")],
            new EvaluationDirectiveModel(EvaluationDirectiveTypes.Topic, "dotnet.csharp-type-system", "try types")));

        Assert.Equal("dotnet.async-concurrency", view!.CompetencyKey);
        Assert.Equal(EvaluationDirectiveTypes.Topic, view.Directive.Type);
        Assert.Equal("dotnet.csharp-type-system", view.Directive.CompetencyKey);
        Assert.Equal("try types", view.Directive.Note);
        Assert.Equal(TurnId, view.TurnId);
        Assert.Equal("mid", view.JudgedLevel);
    }

    [Fact]
    public void Skill_assessments_trim_lowercase_and_keep_mapped_skills()
    {
        var accepted = NormalizeSkills(
            new SkillAssessmentModel(" async-await ", " Intermediate ", " MEDIUM ", "  Explained awaits.  "),
            new SkillAssessmentModel("thread-safety-synchronization", "ADVANCED", "High", "Used a lock correctly."));

        Assert.Equal(2, accepted.Count);
        Assert.Equal(new NormalizedSkillAssessment("async-await", "intermediate", "medium", "Explained awaits."), accepted[0]);
        Assert.Equal(
            new NormalizedSkillAssessment("thread-safety-synchronization", "advanced", "high", "Used a lock correctly."),
            accepted[1]);
    }

    [Fact]
    public void Unmapped_duplicate_blank_and_invalid_skill_assessments_are_dropped()
    {
        var accepted = NormalizeSkills(
            new SkillAssessmentModel("unknown-skill", "intermediate", "medium", "Evidence."),
            new SkillAssessmentModel("async-await", "intermediate", "medium", "First accepted."),
            new SkillAssessmentModel("async-await", "expert", "high", "Duplicate dropped."),
            new SkillAssessmentModel("cancellation", "wizard", "medium", "Invalid proficiency."),
            new SkillAssessmentModel("cancellation", "basic", "certain", "Invalid confidence."),
            new SkillAssessmentModel("cancellation", "basic", "low", "   "),
            new SkillAssessmentModel("parallelism-channels", "basic", "low", new string('a', 2001)),
            new SkillAssessmentModel("cancellation", "basic", "low", "Valid after invalid entries."),
            new SkillAssessmentModel(null, "basic", "low", "Missing key."));

        Assert.Equal(["async-await", "cancellation"], accepted.Select(item => item.SkillKey));
        Assert.Equal("First accepted.", accepted[0].Evidence);
        Assert.Equal("Valid after invalid entries.", accepted[1].Evidence);
    }

    [Fact]
    public void Evidence_at_exactly_two_thousand_characters_is_accepted()
    {
        var accepted = NormalizeSkills(
            new SkillAssessmentModel("async-await", "basic", "low", new string('a', 2000)));

        Assert.Single(accepted);
        Assert.Equal(2000, accepted[0].Evidence.Length);
    }

    [Fact]
    public void Star_is_dropped_when_it_was_not_asked_for()
    {
        Assert.Null(NormalizeStar(Star(), askStar: false)!.Star);
    }

    [Fact]
    public void Completeness_counts_clear_as_one_and_weak_as_a_half()
    {
        var star = NormalizeStar(Star("clear", " Clear ", "weak", "missing"))!.Star!;

        Assert.Equal("clear", star.Task.Rating);
        Assert.Equal(2.5m, star.Completeness);
        Assert.Equal("own", star.Ownership);
        Assert.True(star.MeasurableResult);
    }

    [Fact]
    public void A_missing_part_or_an_unknown_rating_drops_the_star_only()
    {
        var missingPart = NormalizeStar(Star() with { Result = null })!;
        var unknownRating = NormalizeStar(Star(action: "good"))!;

        Assert.Null(missingPart.Star);
        Assert.Null(unknownRating.Star);
        Assert.Single(missingPart.Dimensions);
        Assert.Equal("a better answer", unknownRating.ImprovedAnswer);
    }

    [Fact]
    public void Star_evidence_is_cut_to_300_characters()
    {
        var star = NormalizeStar(Star() with { Action = new StarPartModel("weak", new string('a', 400)) })!.Star!;

        Assert.Equal(300, star.Action.Evidence.Length);
    }

    [Fact]
    public void An_unknown_ownership_is_left_out_and_the_star_is_kept()
    {
        var star = NormalizeStar(Star() with { Ownership = "we", MeasurableResult = null })!.Star!;

        Assert.Null(star.Ownership);
        Assert.Null(star.MeasurableResult);
        Assert.Equal(4m, star.Completeness);
    }

    [Fact]
    public void A_behavioral_turn_never_returns_a_directive()
    {
        var model = Model(
            [Dimension("technical_accuracy", 8m, "A measurable claim.")],
            new EvaluationDirectiveModel(EvaluationDirectiveTypes.Topic, "dotnet.csharp-type-system", "try types"));

        var view = EvaluationValidation.Normalize(model, Rubric(), TurnId, "behavioral.conflict", "mid");

        Assert.Equal(EvaluationDirective.None, view!.Directive);
    }

    private static EvaluationView? NormalizeStar(StarModel star, bool askStar = true) =>
        EvaluationValidation.Normalize(
            Model([Dimension("technical_accuracy", 8m, "A measurable claim.")]) with { Star = star },
            Rubric(),
            TurnId,
            "behavioral.conflict",
            "mid",
            askStar);

    private static StarModel Star(
        string situation = "clear",
        string task = "clear",
        string action = "clear",
        string result = "clear") =>
        new(
            new StarPartModel(situation, "The release was late."),
            new StarPartModel(task, "I owned the fix."),
            new StarPartModel(action, "I split the work."),
            new StarPartModel(result, "We shipped on Friday."),
            "own",
            true);

    private static IReadOnlyList<NormalizedSkillAssessment> NormalizeSkills(params SkillAssessmentModel[] assessments) =>
        EvaluationValidation.NormalizeSkillAssessments(
            new EvaluationModel(
                [Dimension("technical_accuracy", 8m, "A measurable claim.")],
                ["a strength"],
                ["a weakness"],
                "a better answer",
                null,
                assessments),
            MappedSkills());

    private static IReadOnlyList<MappedSkill> MappedSkills() =>
    [
        new MappedSkill("async-await", "Async/await"),
        new MappedSkill("thread-safety-synchronization", "Thread safety and synchronization"),
        new MappedSkill("cancellation", "Cancellation"),
        new MappedSkill("parallelism-channels", "Parallelism and channels"),
    ];

    private static EvaluationView? Normalize(EvaluationModel model) =>
        EvaluationValidation.Normalize(model, Rubric(), TurnId, "dotnet.async-concurrency", "mid");

    private static EvaluationModel Model(
        IReadOnlyList<EvaluationDimensionModel> dimensions,
        EvaluationDirectiveModel? directive = null) =>
        new(dimensions, ["a strength"], ["a weakness"], "a better answer", directive);

    private static EvaluationDimensionModel Dimension(string key, decimal? score, string? evidence) =>
        new(key, "Model Name", score, true, evidence);

    private static RubricSnapshot Rubric() => new(
        "r1",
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
        new HashSet<string>(["dotnet.csharp-type-system", "dotnet.async-concurrency"], StringComparer.Ordinal));
}
