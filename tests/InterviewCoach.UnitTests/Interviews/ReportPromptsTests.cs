using InterviewCoach.Application.Interviews;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.UnitTests.Interviews;

public sealed class ReportPromptsTests
{
    [Fact]
    public void Prompt_requires_plain_language_narrative_and_uses_the_new_version()
    {
        var content = ReportPrompts.UserContent(new ReportPromptInput(
            Plan(),
            "mid",
            "mid",
            "interview",
            new RubricSnapshot(
                "r1",
                [
                    new RubricDimension(
                        "technical_accuracy",
                        "Technical Accuracy",
                        0.5m,
                        "A checkable technical claim.",
                        new Dictionary<string, string> { ["1-2"] = "Wrong." }),
                ],
                new HashSet<string>(["c0"], StringComparer.Ordinal)),
            [new ReportPromptTurn(1, "Question?", "Answer.", "c0", "concept")],
            []));

        Assert.Contains(PlainLanguageRules.FeedbackRules, content);
        Assert.Equal("report-2", ReportPrompts.PromptVersion);
    }

    private static InterviewPlan Plan() => new(
        "dotnet-backend-engineer",
        1,
        "r1",
        "mid",
        "mid",
        27,
        3,
        2,
        InterviewPlanner.PromptVersion,
        "test-reasoning",
        new Dictionary<string, decimal>(StringComparer.Ordinal) { ["concept"] = 0.5m },
        new PlanDifficulty("junior", "senior"),
        new AdaptationRules(3, 2),
        [
            new PlanCompetency("c0", "C Zero", 0.6m, 13, 4, "mid", "objective text", ["seed one"]),
        ]);
}
