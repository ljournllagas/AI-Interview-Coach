using InterviewCoach.Infrastructure.CareerProfiles;

namespace InterviewCoach.UnitTests.CareerProfiles;

public sealed class SeedContentTests
{
    [Fact]
    public void Real_content_is_valid()
    {
        var set = Load();

        Assert.Empty(set.Violations);
        Assert.Equal(9, set.Files.Count);
        Assert.Equal(
            new[]
            {
                "ai-engineer",
                "cloud-solutions-architect",
                "data-engineer",
                "dotnet-backend-engineer",
                "dotnet-backend-engineer",
                "engineering-manager",
                "ml-platform-engineer",
                "platform-sre-engineer",
                "security-engineer",
            },
            set.Files.Select(file => file.Content.ProfileKey));
    }

    [Fact]
    public void Real_rubrics_match_R3()
    {
        var set = Load();
        string[] expectedKeys = ["technical_accuracy", "depth_of_knowledge", "communication_clarity", "confidence_delivery", "practical_application"];
        decimal[] expectedWeights = [0.35m, 0.25m, 0.20m, 0.10m, 0.10m];

        foreach (var file in set.Files)
        {
            Assert.Equal("1", file.Content.Rubric.RubricVersion);
            Assert.Equal(expectedKeys, file.Content.Rubric.Dimensions.Select(dimension => dimension.Key));
            Assert.Equal(expectedWeights, file.Content.Rubric.Dimensions.Select(dimension => dimension.Weight));
        }

        var dotnet = Dimensions("dotnet-backend-engineer");
        var ai = Dimensions("ai-engineer");
        foreach (var key in new[] { "communication_clarity", "confidence_delivery" })
        {
            var left = dotnet.Single(dimension => dimension.Key == key);
            var right = ai.Single(dimension => dimension.Key == key);
            Assert.Equal(left.Key, right.Key);
            Assert.Equal(left.DisplayName, right.DisplayName);
            Assert.Equal(left.Weight, right.Weight);
            Assert.Equal(left.EvidenceRequirement, right.EvidenceRequirement);
            Assert.Equal(
                left.Anchors.OrderBy(anchor => anchor.Key),
                right.Anchors.OrderBy(anchor => anchor.Key));
        }
    }

    [Fact]
    public void Real_coding_capabilities_match_R3()
    {
        var set = Load();

        var dotnet = Latest(set, "dotnet-backend-engineer").Content.CodingCapabilities;
        var ai = Latest(set, "ai-engineer").Content.CodingCapabilities;

        Assert.Equal([new CodingCapability("csharp", "static-review", true, false)], dotnet);
        Assert.Empty(ai);
        foreach (var profileKey in new[]
        {
            "cloud-solutions-architect",
            "data-engineer",
            "engineering-manager",
            "ml-platform-engineer",
            "platform-sre-engineer",
            "security-engineer",
        })
        {
            Assert.Empty(Latest(set, profileKey).Content.CodingCapabilities);
        }
    }

    [Fact]
    public void Researched_2027_profiles_have_complete_18_competency_shape()
    {
        var set = Load();
        string[] researched =
        [
            "cloud-solutions-architect",
            "data-engineer",
            "engineering-manager",
            "ml-platform-engineer",
            "platform-sre-engineer",
            "security-engineer",
        ];

        foreach (var profileKey in researched)
        {
            var profile = Latest(set, profileKey).Content;

            Assert.Equal("1", profile.Rubric.RubricVersion);
            Assert.Equal(18, profile.Competencies.Count);
            Assert.Equal(6, profile.Competencies.Select(competency => competency.Category).Distinct().Count());
            Assert.All(
                profile.Competencies.GroupBy(competency => competency.Category),
                group => Assert.Equal(3, group.Count()));
            Assert.Equal(1m, profile.Competencies.Sum(competency => competency.CoverageWeight));
        }
    }

    [Fact]
    public void Dotnet_v2_adds_the_exact_code_writing_mix()
    {
        var set = Load();

        var v1 = set.Files.Single(file =>
            file.Content.ProfileKey == "dotnet-backend-engineer" && file.Content.Version == 1);
        var v2 = set.Files.Single(file =>
            file.Content.ProfileKey == "dotnet-backend-engineer" && file.Content.Version == 2);

        Assert.Equal(v1.Content.DisplayName, v2.Content.DisplayName);
        Assert.Equal(v1.Content.Description, v2.Content.Description);
        Assert.Equal(v1.Content.Rubric.RubricVersion, v2.Content.Rubric.RubricVersion);
        Assert.Contains("codeWriting", v2.Content.ChangeNotes ?? string.Empty);

        AssertShare(v2, "junior", "concept", 0.30m);
        AssertShare(v2, "junior", "scenarioDesign", 0.20m);
        AssertShare(v2, "junior", "diagnoseDebug", 0.20m);
        AssertShare(v2, "junior", "codeReading", 0.10m);
        AssertShare(v2, "junior", "codeWriting", 0.20m);
        AssertShare(v2, "mid", "concept", 0.20m);
        AssertShare(v2, "mid", "scenarioDesign", 0.25m);
        AssertShare(v2, "mid", "diagnoseDebug", 0.20m);
        AssertShare(v2, "mid", "codeReading", 0.15m);
        AssertShare(v2, "mid", "codeWriting", 0.20m);
        AssertShare(v2, "senior", "concept", 0.10m);
        AssertShare(v2, "senior", "scenarioDesign", 0.35m);
        AssertShare(v2, "senior", "diagnoseDebug", 0.20m);
        AssertShare(v2, "senior", "codeReading", 0.15m);
        AssertShare(v2, "senior", "codeWriting", 0.20m);
        AssertShare(v2, "architect", "concept", 0.05m);
        AssertShare(v2, "architect", "scenarioDesign", 0.50m);
        AssertShare(v2, "architect", "diagnoseDebug", 0.15m);
        AssertShare(v2, "architect", "codeReading", 0.10m);
        AssertShare(v2, "architect", "codeWriting", 0.20m);
    }

    [Fact]
    public void Real_competency_shape_matches_R3()
    {
        foreach (var file in Load().Files)
        {
            Assert.All(
                file.Content.Competencies.GroupBy(competency => competency.Category),
                group => Assert.InRange(group.Count(), 2, 4));

            Assert.All(file.Content.Competencies, competency =>
            {
                Assert.InRange(competency.Skills.Count, 3, 5);
                Assert.InRange(competency.ScenarioSeeds.Count, 2, 3);
            });
        }
    }

    private static void AssertShare(LoadedVersionFile file, string level, string type, decimal expected) =>
        Assert.Equal(expected, file.Content.QuestionTypeMix[level][type]);

    private static ContentSet Load() => CareerProfileContentLoader.Load(RepoPaths.CareerProfileContent);

    private static IReadOnlyList<RubricDimension> Dimensions(string profileKey) =>
        Latest(Load(), profileKey).Content.Rubric.Dimensions;

    private static LoadedVersionFile Latest(ContentSet set, string profileKey) =>
        set.Files
            .Where(file => file.Content.ProfileKey == profileKey)
            .OrderByDescending(file => file.Content.Version)
            .First();
}
