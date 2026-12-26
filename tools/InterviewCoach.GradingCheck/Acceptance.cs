using System.Globalization;
using System.Text.Json;

namespace InterviewCoach.GradingCheck;

public static class Acceptance
{
    // Returns the exit code: 0 copied, 2 refused.
    public static int Accept(string runFolder, string? acceptedBy, string repoRoot, TimeProvider clock, TextWriter console)
    {
        if (string.IsNullOrWhiteSpace(acceptedBy))
        {
            console.WriteLine("--accept needs --accepted-by <name>.");
            return 2;
        }

        var source = Path.Combine(runFolder, "result.json");
        if (!File.Exists(source))
        {
            console.WriteLine($"No result.json in '{runFolder}'.");
            return 2;
        }

        var result = JsonSerializer.Deserialize<GradingResult>(File.ReadAllText(source), GradingResult.Json)!;
        var failures = BaselineGate.Completeness(result, CheckSets.Load(repoRoot));
        if (failures.Count > 0)
        {
            foreach (var failure in failures)
            {
                console.WriteLine(failure);
            }

            return 2;
        }

        var folder = Path.Combine(repoRoot, "tests", "grading-checks", "results");
        Directory.CreateDirectory(folder);
        var name = string.Create(
            CultureInfo.InvariantCulture,
            $"{result.PromptVersion}__{result.ModelId}__{result.RunAt.UtcDateTime:yyyy-MM-dd}.json");
        var accepted = result with { Accepted = true, AcceptedBy = acceptedBy, AcceptedAt = clock.GetUtcNow() };
        File.WriteAllText(Path.Combine(folder, name), JsonSerializer.Serialize(accepted, GradingResult.Json));
        console.WriteLine($"Accepted: tests/grading-checks/results/{name}");
        return 0;
    }
}
