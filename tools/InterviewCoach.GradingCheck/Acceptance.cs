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

        var text = File.ReadAllText(source);
        using var document = JsonDocument.Parse(text);
        // A design check result has rounds; a grading result has profiles.
        if (document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("rounds", out _))
        {
            var design = JsonSerializer.Deserialize<DesignCheckResult>(text, GradingResult.Json)!;
            return Store(
                DesignCheckGate.Completeness(design, DesignCheckSet.Load(repoRoot)),
                design with { Accepted = true, AcceptedBy = acceptedBy, AcceptedAt = clock.GetUtcNow() },
                "tests/grading-checks/results/design-check", design.PromptVersion, design.ModelId, design.RunAt,
                repoRoot, console);
        }

        var result = JsonSerializer.Deserialize<GradingResult>(text, GradingResult.Json)!;
        return Store(
            BaselineGate.Completeness(result, CheckSets.Load(repoRoot)),
            result with { Accepted = true, AcceptedBy = acceptedBy, AcceptedAt = clock.GetUtcNow() },
            "tests/grading-checks/results", result.PromptVersion, result.ModelId, result.RunAt, repoRoot, console);
    }

    private static int Store<T>(
        IReadOnlyList<string> failures, T accepted, string relativeFolder, string promptVersion, string modelId,
        DateTimeOffset runAt, string repoRoot, TextWriter console)
    {
        if (failures.Count > 0)
        {
            foreach (var failure in failures)
            {
                console.WriteLine(failure);
            }

            return 2;
        }

        var folder = Path.Combine(repoRoot, relativeFolder);
        Directory.CreateDirectory(folder);
        var name = string.Create(
            CultureInfo.InvariantCulture, $"{promptVersion}__{modelId}__{runAt.UtcDateTime:yyyy-MM-dd}.json");
        File.WriteAllText(Path.Combine(folder, name), JsonSerializer.Serialize(accepted, GradingResult.Json));
        console.WriteLine($"Accepted: {relativeFolder}/{name}");
        return 0;
    }
}
