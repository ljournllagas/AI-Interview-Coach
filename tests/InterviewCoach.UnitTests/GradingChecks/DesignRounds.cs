using System.Text.Json.Nodes;
using InterviewCoach.GradingCheck;
using InterviewCoach.Infrastructure.DesignProblems;

namespace InterviewCoach.UnitTests.GradingChecks;

// Design check files over the real, embedded design problems.
internal static class DesignRounds
{
    public const string Problem = "dotnet-order-intake";

    public const string Schema = "tests/grading-checks/schema/design-check.schema.json";

    public static IReadOnlyList<string> LevelItems { get; } = DesignProblemCatalog.Find(Problem)!.Checklist
        .Where(item => item.Levels.Contains("mid"))
        .Select(item => item.Id)
        .ToList();

    public static JsonObject Round(string quality, string status = "met") => new()
    {
        ["id"] = $"design:order-intake:{quality}",
        ["profileKey"] = "dotnet-backend-engineer",
        ["problemId"] = Problem,
        ["level"] = "mid",
        ["quality"] = quality,
        ["answers"] = new JsonArray(
            new JsonObject { ["stage"] = "requirements", ["answer"] = $"SECRET-ANSWER {quality} requirements" },
            new JsonObject { ["stage"] = "high_level", ["answer"] = "A queue." },
            new JsonObject { ["stage"] = "deep_dive", ["answer"] = "An idempotency key." },
            new JsonObject { ["stage"] = "failure", ["answer"] = "A dead letter queue." },
            new JsonObject { ["stage"] = "summary", ["answer"] = "The trade-off is delay." }),
        ["board"] = null,
        ["expectedChecklist"] = new JsonObject(LevelItems.Select(id => KeyValuePair.Create(id, (JsonNode?)status))),
        ["labelStatus"] = "draft",
    };

    public static JsonObject Board() => new()
    {
        ["version"] = 1,
        ["nodes"] = new JsonArray(
            new JsonObject { ["id"] = "n1", ["label"] = "SECRET-NODE queue", ["kind"] = "queue" }),
        ["links"] = new JsonArray(),
        ["source"] = "list",
    };

    public static void Write(TempRepo repo, params JsonObject[] rounds)
    {
        var schema = Path.Combine(repo.Root, Schema);
        File.Copy(Path.Combine(TempRepo.Real, Schema), schema, overwrite: true);
        File.WriteAllText(
            Path.Combine(repo.Root, "tests", "grading-checks", DesignCheckSet.FileName),
            new JsonObject { ["rounds"] = new JsonArray([.. rounds]) }.ToJsonString());
    }

    // What a run records when every call returns exactly the expected statuses.
    public static DesignCheckResult Result(IReadOnlyList<LoadedDesignRound> rounds, int repeats = 3) => new(
        "design-check-1", "gemini-4-hydrogen", new DateTimeOffset(2026, 12, 26, 1, 0, 0, TimeSpan.Zero), repeats,
        rounds.Select(item => new DesignRoundResult(
            item.Round.Id,
            item.Hash,
            Enumerable.Range(0, repeats)
                .Select(_ => new DesignRoundCall(true, item.Round.ExpectedChecklist))
                .ToList())).ToList(),
        1, 1, new TokenUsage(1, 1, 0), 0.1m, false, null, null);
}
