using System.Text.Json;
using InterviewCoach.GradingCheck;
using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.UnitTests.GradingChecks;

public sealed class GradingCheckBaselineTests
{
    [Fact]
    public void The_committed_results_pass_the_gate_for_the_current_prompt_and_the_deployed_model()
    {
        var root = CheckSets.FindRepoRoot(AppContext.BaseDirectory);
        var deployed = JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(root, "deploy", "cloudrun.env.json")))!;
        var results = Directory.GetFiles(Path.Combine(root, "tests", "grading-checks", "results"), "*.json")
            .Select(path => JsonSerializer.Deserialize<GradingResult>(File.ReadAllText(path), GradingResult.Json)!)
            .ToList();

        Assert.Empty(BaselineGate.Check(
            results, CheckSets.Load(root), EvaluationPrompts.PromptVersion, deployed["Gemini__ReasoningModelId"]));
    }
}
