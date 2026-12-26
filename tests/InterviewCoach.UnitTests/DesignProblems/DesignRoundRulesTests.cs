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
}
