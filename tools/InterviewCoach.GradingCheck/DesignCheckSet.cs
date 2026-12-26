using System.Security.Cryptography;
using System.Text.Json;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Infrastructure.DesignProblems;
using InterviewCoach.Infrastructure.Interviews;
using Json.Schema;

namespace InterviewCoach.GradingCheck;

public sealed record DesignRound(
    string Id, string ProfileKey, string ProblemId, string Level, string Quality,
    IReadOnlyList<DesignCheckAnswer> Answers, DesignBoardInput? Board,
    IReadOnlyDictionary<string, string> ExpectedChecklist, string LabelStatus);

public sealed record DesignRoundFile(IReadOnlyList<DesignRound> Rounds);

public sealed record LoadedDesignRound(DesignRound Round, DesignProblem Problem, string Hash)
{
    public IReadOnlyList<DesignChecklistItem> LevelItems =>
        Problem.Checklist.Where(item => item.Levels.Contains(Round.Level)).ToList();
}

// The hand-labelled design rounds of tests/grading-checks. The rules for the profile check files do not apply.
public static class DesignCheckSet
{
    public const string FileName = "design-check.json";

    public static IReadOnlyList<LoadedDesignRound> Load(string repoRoot)
    {
        var directory = Path.Combine(repoRoot, "tests", "grading-checks");
        var schema = JsonSchema.FromText(
            File.ReadAllText(Path.Combine(directory, "schema", "design-check.schema.json")),
            new BuildOptions { SchemaRegistry = new SchemaRegistry() });
        var file = CheckSets.Parse<DesignRoundFile>(Path.Combine(directory, FileName), FileName, schema);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        return file.Rounds.Select(round => Check(round, ids)).ToList();
    }

    private static LoadedDesignRound Check(DesignRound round, HashSet<string> ids)
    {
        CheckFileException Refused(string message) => new($"{FileName}: {round.Id}: {message}");

        if (!ids.Add(round.Id))
        {
            throw Refused("duplicate round id.");
        }

        var problem = DesignProblemCatalog.For(round.ProfileKey).FirstOrDefault(item => item.Id == round.ProblemId)
            ?? throw Refused($"profile '{round.ProfileKey}' has no design problem '{round.ProblemId}'.");
        if (!problem.Levels.Contains(round.Level))
        {
            throw Refused($"the problem has no level '{round.Level}'.");
        }

        if (round.Board is not null && DesignBoardRules.Normalize(round.Board).Error is { } error)
        {
            throw Refused($"board: {error}");
        }

        var loaded = new LoadedDesignRound(round, problem, string.Empty);
        if (!loaded.LevelItems.Select(item => item.Id).ToHashSet(StringComparer.Ordinal)
                .SetEquals(round.ExpectedChecklist.Keys))
        {
            throw Refused("expectedChecklist must name each checklist item of the level, and no other.");
        }

        return loaded with { Hash = Hash(loaded) };
    }

    // All that the model reads and all that it is held to. The round id and quality are not part of it.
    private static string Hash(LoadedDesignRound loaded) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            loaded.Round.ProfileKey,
            loaded.Round.ProblemId,
            loaded.Round.Level,
            loaded.Round.Answers,
            loaded.Round.Board,
            Expected = new SortedDictionary<string, string>(
                loaded.Round.ExpectedChecklist.ToDictionary(), StringComparer.Ordinal),
            loaded.Problem.Title,
            loaded.Problem.Goal,
            loaded.Problem.Context,
            loaded.Problem.Constraints,
            Checklist = loaded.LevelItems,
        })));
}
