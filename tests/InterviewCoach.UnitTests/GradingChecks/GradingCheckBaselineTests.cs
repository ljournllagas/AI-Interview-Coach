using System.Text.Json;
using InterviewCoach.GradingCheck;
using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.UnitTests.GradingChecks;

public sealed class GradingCheckBaselineTests
{
    // Paid runs the owner waived on 2026-12-26 (no Gemini credits, D-155). The gate applies again as soon as
    // a result for the pair is committed; delete the entry then.
    private static readonly (string Prompt, string Model)[] WaivedRuns = [("answer-eval-7", "gemini-4-hydrogen"), ("answer-eval-8", "gemini-4-hydrogen")];

    [Fact]
    public void The_committed_results_pass_the_gate_for_the_current_prompt_and_the_deployed_model()
    {
        var root = CheckSets.FindRepoRoot(AppContext.BaseDirectory);
        var deployed = JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(root, "deploy", "cloudrun.env.json")))!;
        var results = Directory.GetFiles(Path.Combine(root, "tests", "grading-checks", "results"), "*.json")
            .Select(path => JsonSerializer.Deserialize<GradingResult>(File.ReadAllText(path), GradingResult.Json)!)
            .ToList();

        var model = deployed["Gemini__ReasoningModelId"];
        var run = (EvaluationPrompts.PromptVersion, model);
        Assert.SkipWhen(
            WaivedRuns.Contains(run) && !results.Any(result => (result.PromptVersion, result.ModelId) == run),
            $"NOT MEASURED: the grading run for {EvaluationPrompts.PromptVersion} was waived (D-155, D-163).");

        Assert.Empty(BaselineGate.Check(results, CheckSets.Load(root), EvaluationPrompts.PromptVersion, model));
    }
}
