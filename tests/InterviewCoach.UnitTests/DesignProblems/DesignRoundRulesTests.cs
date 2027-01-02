using InterviewCoach.Application.Interviews;

namespace InterviewCoach.UnitTests.DesignProblems;

public sealed class DesignRoundRulesTests
{
    private static readonly HashSet<string> Published = ["lead", "support"];

    private static DesignProblem Problem(string id, string reviewStatus = "reviewed", params string[] levels) => new(
        id, "Title", levels.Length == 0 ? ["mid", "senior"] : levels, "Goal", "Context", ["Constraint"],
        "lead", ["support"], [], [], reviewStatus);

    [Theory]
    [InlineData("draft", false, 0)]
    [InlineData("draft", true, 1)]
    [InlineData("released", false, 1)]
    [InlineData("reviewed", false, 1)]
    public void A_draft_problem_is_available_only_when_drafts_are_allowed(string status, bool allowDraft, int count) =>
        Assert.Equal(count, DesignRoundRules.Available([Problem("p", status)], "mid", Published, allowDraft).Count);

    [Fact]
    public void A_problem_needs_the_level_and_every_competency_in_the_published_version()
    {
        Assert.Empty(DesignRoundRules.Available([Problem("p")], "architect", Published, false));
        Assert.Empty(DesignRoundRules.Available([Problem("p")], "mid", new HashSet<string> { "lead" }, false));
        Assert.Empty(DesignRoundRules.Available([Problem("p")], "mid", new HashSet<string> { "support" }, false));
    }

    private static readonly Dictionary<string, IReadOnlyList<string>> Skills = new()
    {
        ["lead"] = ["shared"],
        ["support"] = [],
        ["queues"] = ["messaging", "retries"],
    };

    private static DesignProblem Pick(
        IReadOnlyList<DesignProblem> available, DesignAttempt[]? attempts = null, params string[] jobSkills) =>
        DesignRoundRules.Select(available, "mid", attempts ?? [], jobSkills.ToHashSet(), Skills);

    private static DesignAttempt Attempt(string problemId, int day, string level = "mid") =>
        new(problemId, level, new DateTimeOffset(2026, 12, day, 0, 0, 0, TimeSpan.Zero));

    [Fact]
    public void A_problem_done_at_this_level_is_dropped_unless_each_is_done()
    {
        var problems = new[] { Problem("a"), Problem("b") };

        Assert.Equal("b", Pick(problems, [Attempt("a", 1)]).Id);
        Assert.Equal("a", Pick(problems, [Attempt("a", 1), Attempt("b", 2)]).Id);
    }

    [Fact]
    public void The_job_skills_pick_the_problem_that_matches_the_most_and_no_match_is_ignored()
    {
        var problems = new[] { Problem("a"), Problem("b") with { SupportCompetencyKeys = ["queues"] } };

        Assert.Equal("b", Pick(problems, null, "shared", "messaging").Id);
        Assert.Equal("a", Pick(problems, null, "unknown").Id);
    }

    [Fact]
    public void Never_done_beats_done_then_the_oldest_newest_start_then_file_order()
    {
        var problems = new[] { Problem("a"), Problem("b"), Problem("c") };

        // "a" was done at another level only, so it stays, but a never done problem goes first.
        Assert.Equal("b", Pick(problems, [Attempt("a", 1, "senior")]).Id);
        Assert.Equal("b", Pick(problems,
            [Attempt("a", 1), Attempt("a", 9), Attempt("b", 3), Attempt("c", 5)]).Id);
        Assert.Equal("a", Pick(problems).Id);
    }

    private static readonly PlanStage[] Stages =
    [
        new(DesignStages.Requirements, 12),
        new(DesignStages.HighLevel, 25),
        new(DesignStages.DeepDive, 33),
        new(DesignStages.Failure, 20),
        new(DesignStages.Summary, 10),
    ];

    private static string[] Turns(int count, string stage) => Enumerable.Repeat(stage, count).ToArray();

    [Theory]
    [InlineData("requirements", 1, 301, "requirements")]
    [InlineData("requirements", 1, 302, "high_level")]
    [InlineData("requirements", 1, 2000, "high_level")]
    [InlineData("high_level", 3, 400, "high_level")]
    [InlineData("high_level", 4, 400, "deep_dive")]
    [InlineData("deep_dive", 1, 1764, "failure")]
    [InlineData("failure", 1, 2268, "summary")]
    [InlineData("summary", 1, 9999, "summary")]
    [InlineData("summary", 4, 9999, "summary")]
    public void The_stage_moves_one_step_at_its_end_time_or_after_four_turns(
        string current, int turns, int activeSeconds, string next) =>
        Assert.Equal(next, DesignRoundRules.NextStage(45, Stages, Turns(turns, current), activeSeconds));

    [Theory]
    [InlineData(4, true, true)]
    [InlineData(4, false, false)]
    [InlineData(3, true, false)]
    public void The_round_is_complete_after_the_fourth_summary_answer(int turns, bool answered, bool complete) =>
        Assert.Equal(complete, DesignRoundRules.RoundComplete(["failure", .. Turns(turns, "summary")], answered));

    [Fact]
    public void Deep_dive_and_failure_turns_rotate_the_supports_and_the_other_stages_use_the_lead()
    {
        var plan = Plan("lead", "a", "b");
        var turnStages = new List<string> { "requirements", "high_level" };
        var keys = new List<string>();
        foreach (var stage in new[] { "deep_dive", "deep_dive", "deep_dive", "failure" })
        {
            keys.Add(DesignRoundRules.CompetencyFor(plan, stage, turnStages));
            turnStages.Add(stage);
        }

        Assert.Equal(["a", "b", "a", "b"], keys);
        foreach (var stage in new[] { "requirements", "high_level", "summary" })
        {
            Assert.Equal("lead", DesignRoundRules.CompetencyFor(plan, stage, turnStages));
        }
    }

    private static InterviewPlan Plan(params string[] keys) => new(
        "profile", 1, "r1", "mid", "mid", 42, 3, 2, InterviewPlanner.PromptVersion, "model",
        new Dictionary<string, decimal> { ["scenarioDesign"] = 1m },
        new PlanDifficulty("mid", "mid"),
        new AdaptationRules(3, 2),
        keys.Select(key => new PlanCompetency(key, key, 0.5m, 1, 1, "mid", "objective", [])).ToList());
}
