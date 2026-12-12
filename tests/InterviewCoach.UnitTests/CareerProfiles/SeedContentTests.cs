using InterviewCoach.Infrastructure.CareerProfiles;

namespace InterviewCoach.UnitTests.CareerProfiles;

public sealed class SeedContentTests
{
    [Fact]
    public void Real_content_is_valid()
    {
        var set = Load();

        Assert.Empty(set.Violations);
        Assert.Equal(2, set.Files.Count);
        Assert.Equal(["ai-engineer", "dotnet-backend-engineer"], set.Files.Select(file => file.Content.ProfileKey));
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

        var dotnet = set.Files.Single(file => file.Content.ProfileKey == "dotnet-backend-engineer").Content.CodingCapabilities;
        var ai = set.Files.Single(file => file.Content.ProfileKey == "ai-engineer").Content.CodingCapabilities;

        Assert.Equal([new CodingCapability("csharp", "static-review", true, false)], dotnet);
        Assert.Empty(ai);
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

    private static ContentSet Load() => CareerProfileContentLoader.Load(RepoPaths.CareerProfileContent);

    private static IReadOnlyList<RubricDimension> Dimensions(string profileKey) =>
        Load().Files.Single(file => file.Content.ProfileKey == profileKey).Content.Rubric.Dimensions;
}
