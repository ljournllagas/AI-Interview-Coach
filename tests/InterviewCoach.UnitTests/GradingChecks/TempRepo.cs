using System.Text.Json.Nodes;
using InterviewCoach.GradingCheck;

namespace InterviewCoach.UnitTests.GradingChecks;

// A throwaway repository root: the real profile content and schema, plus the check file a test writes.
internal sealed class TempRepo : IDisposable
{
    public const string Profile = "dotnet-backend-engineer";

    public static readonly string Real = CheckSets.FindRepoRoot(AppContext.BaseDirectory);

    public TempRepo()
    {
        File.WriteAllText(Path.Combine(Root, "InterviewCoach.slnx"), "<Solution />");
        var content = Path.Combine(Real, "content", "career-profiles");
        foreach (var source in Directory.EnumerateFiles(content, "*.json", SearchOption.AllDirectories))
        {
            Copy(source, Path.Combine(Root, "content", "career-profiles", Path.GetRelativePath(content, source)));
        }

        const string schema = "tests/grading-checks/schema/grading-check.schema.json";
        Copy(Path.Combine(Real, schema), Path.Combine(Root, schema));
    }

    public string Root { get; } = Directory.CreateTempSubdirectory("grading-check-").FullName;

    public static JsonObject Sample(string quality, string group = "dotnet:async-concurrency:mid:01") => new()
    {
        ["id"] = group.Replace(":01", $":{quality}:01", StringComparison.Ordinal),
        ["groupId"] = group,
        ["competencyKey"] = "dotnet.async-concurrency",
        ["questionType"] = "diagnoseDebug",
        ["targetLevel"] = "mid",
        ["judgedLevel"] = "mid",
        ["question"] = "Why does a controller that calls .Result hang under load?",
        ["answer"] = $"SECRET-ANSWER {quality}",
        ["quality"] = quality,
        ["labelStatus"] = "draft",
        ["labeledBy"] = "claude",
        ["labeledAt"] = "2026-12-26",
    };

    public static JsonObject BehavioralSample(string quality = "strong", string rating = "clear")
    {
        var sample = Sample(quality, "dotnet:behavioral-conflict:senior:01");
        sample["competencyKey"] = "behavioral.conflict";
        sample["questionType"] = "behavioral";
        sample["expectedStar"] = new JsonObject
        {
            ["situation"] = rating,
            ["task"] = rating,
            ["action"] = rating,
            ["result"] = rating,
        };
        return sample;
    }

    public static JsonObject CheckFile(params JsonObject[] samples) => new()
    {
        ["profileKey"] = Profile,
        ["profileVersion"] = 3,
        ["rubricVersion"] = "2",
        ["samples"] = new JsonArray([.. samples]),
    };

    public static JsonObject ThreeSamples() => CheckFile(Sample("strong"), Sample("adequate"), Sample("weak"));

    // The three samples plus an injection, so that every step 1 metric has a value.
    public static JsonObject FourSamples() =>
        CheckFile(Sample("strong"), Sample("adequate"), Sample("weak"), Sample("injection"));

    public void Write(JsonObject file, string name = Profile) =>
        File.WriteAllText(Path.Combine(Root, "tests", "grading-checks", $"{name}.json"), file.ToJsonString());

    public void Dispose() => Directory.Delete(Root, recursive: true);

    private static void Copy(string source, string target)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(source, target);
    }
}
