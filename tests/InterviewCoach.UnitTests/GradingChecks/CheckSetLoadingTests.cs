using System.Text.Json.Nodes;
using InterviewCoach.GradingCheck;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.UnitTests.GradingChecks;

public sealed class CheckSetLoadingTests
{
    [Fact]
    public void FromContent_uses_the_version_file_rubric()
    {
        var profile = CareerProfileContentLoader.Load(Path.Combine(TempRepo.Real, "content", "career-profiles")).Files
            .Single(f => f.Content.ProfileKey == TempRepo.Profile && f.Content.Version == 3).Content;

        var rubric = RubricSnapshot.FromContent(profile);

        Assert.Equal("2", rubric.RubricVersion);
        Assert.Equal(profile.Rubric.Dimensions, rubric.Dimensions);
        Assert.Contains("dotnet.async-concurrency", rubric.CompetencyKeys);
    }

    [Fact]
    public void Load_reads_a_valid_file()
    {
        using var repo = new TempRepo();
        var strong = TempRepo.Sample("strong");
        strong["expected"] = new JsonObject
        {
            ["technical_accuracy"] = new JsonObject { ["score"] = 8, ["tolerance"] = 1 },
            ["confidence_delivery"] = new JsonObject { ["assessed"] = false },
        };
        repo.Write(TempRepo.CheckFile(strong, TempRepo.Sample("weak"), TempRepo.Sample("injection")));

        var loaded = Assert.Single(CheckSets.Load(repo.Root, [TempRepo.Profile]));

        Assert.Equal(3, loaded.File.ProfileVersion);
        Assert.Equal(3, loaded.Profile.Version);
        Assert.Equal(64, loaded.File.Samples[0].Hash.Length);
        Assert.Equal(8, loaded.File.Samples[0].Expected!["technical_accuracy"].Score);
        Assert.False(loaded.File.Samples[0].Expected!["confidence_delivery"].Assessed);
        Assert.Equal("async/await and Task", loaded.SkillNames["async-await"]);
    }

    [Fact]
    public void Hash_changes_with_each_hashed_field_and_not_with_notes()
    {
        var sample = new CheckSample(
            "id", "group", "competency", "concept", "mid", "mid", "q", "a", "weak", "draft", "claude", "2026-12-26");

        CheckSample[] changed =
        [
            sample with { Question = "other" },
            sample with { Answer = "other" },
            sample with { Quality = "strong" },
            sample with { GroupId = "other" },
            sample with { CompetencyKey = "other" },
            sample with { QuestionType = "other" },
            sample with { TargetLevel = "senior" },
            sample with { JudgedLevel = "senior" },
        ];

        Assert.All(changed, other => Assert.NotEqual(sample.Hash, other.Hash));
        Assert.Equal(sample.Hash, (sample with { Notes = "n", LabelStatus = "reviewed" }).Hash);
    }

    [Theory]
    [InlineData("extra sample property", "extra")]
    [InlineData("missing labeledAt", "labeledAt")]
    [InlineData("unknown profile version", "99")]
    [InlineData("wrong rubric version", "rubricVersion")]
    [InlineData("unknown competency", "dotnet.nope")]
    [InlineData("unknown expected dimension", "nope")]
    [InlineData("duplicate id", "dotnet:async-concurrency:mid:strong:01")]
    [InlineData("injection without weak", "injection")]
    [InlineData("unknown requested profile", "nope")]
    [InlineData("two files for one profile", TempRepo.Profile)]
    [InlineData("not json", "dotnet-backend-engineer.json")]
    public void Load_rejects(string fault, string named)
    {
        using var repo = new TempRepo();
        var file = TempRepo.CheckFile(TempRepo.Sample("strong"), TempRepo.Sample("weak"));
        var sample = file["samples"]![0]!.AsObject();
        IReadOnlyList<string>? profiles = null;
        switch (fault)
        {
            case "extra sample property":
                sample["extra"] = 1;
                break;
            case "missing labeledAt":
                sample.Remove("labeledAt");
                break;
            case "unknown profile version":
                file["profileVersion"] = 99;
                break;
            case "wrong rubric version":
                file["rubricVersion"] = "1";
                break;
            case "unknown competency":
                sample["competencyKey"] = "dotnet.nope";
                break;
            case "unknown expected dimension":
                sample["expected"] = new JsonObject { ["nope"] = new JsonObject { ["assessed"] = false } };
                break;
            case "duplicate id":
                file["samples"]!.AsArray().Add(TempRepo.Sample("strong"));
                break;
            case "injection without weak":
                file["samples"]!.AsArray().Add(TempRepo.Sample("injection", "dotnet:other:mid:01"));
                break;
            case "unknown requested profile":
                profiles = ["nope"];
                break;
            case "two files for one profile":
                repo.Write(TempRepo.CheckFile(TempRepo.Sample("adequate")), "copy");
                break;
        }

        repo.Write(file);
        if (fault == "not json")
        {
            File.WriteAllText(Path.Combine(repo.Root, "tests", "grading-checks", $"{TempRepo.Profile}.json"), "{");
        }

        var error = Assert.Throws<CheckFileException>(() => CheckSets.Load(repo.Root, profiles));

        Assert.Contains(named, error.Message, StringComparison.Ordinal);
    }
}
