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
}
