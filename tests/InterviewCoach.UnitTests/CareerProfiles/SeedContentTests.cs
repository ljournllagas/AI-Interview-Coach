using InterviewCoach.Infrastructure.CareerProfiles;

namespace InterviewCoach.UnitTests.CareerProfiles;

public sealed class SeedContentTests
{
    [Fact]
    public void Real_content_is_valid()
    {
        var set = Load();

        Assert.Empty(set.Violations);
        Assert.Equal(44, set.Files.Count);
        Assert.Equal(
            new[]
            {
                "ai-engineer",
                "ai-engineer",
                "cloud-solutions-architect",
                "cloud-solutions-architect",
                "cloud-solutions-architect",
                "cloud-solutions-architect",
                "cloud-solutions-architect",
                "cloud-solutions-architect",
                "data-engineer",
                "data-engineer",
                "data-engineer",
                "data-engineer",
                "data-engineer",
                "data-engineer",
                "data-scientist",
                "dotnet-backend-engineer",
                "dotnet-backend-engineer",
                "dotnet-backend-engineer",
                "engineering-manager",
                "engineering-manager",
                "engineering-manager",
                "engineering-manager",
                "engineering-manager",
                "engineering-manager",
                "forward-deployed-ai-engineer",
                "full-stack-product-engineer",
                "ml-platform-engineer",
                "ml-platform-engineer",
                "ml-platform-engineer",
                "ml-platform-engineer",
                "ml-platform-engineer",
                "ml-platform-engineer",
                "platform-sre-engineer",
                "platform-sre-engineer",
                "platform-sre-engineer",
                "platform-sre-engineer",
                "platform-sre-engineer",
                "platform-sre-engineer",
                "security-engineer",
                "security-engineer",
                "security-engineer",
                "security-engineer",
                "security-engineer",
                "security-engineer",
            },
            set.Files.Select(file => file.Content.ProfileKey));
    }

    [Fact]
    public void Real_rubrics_match_R3()
    {
        var set = Load();
        string[] expectedKeys = ["technical_accuracy", "depth_of_knowledge", "communication_clarity", "confidence_delivery", "practical_application"];
        decimal[] legacyWeights = [0.35m, 0.25m, 0.20m, 0.10m, 0.10m];
        var currentWeights = new Dictionary<string, decimal[]>
        {
            ["dotnet-backend-engineer"] = [0.35m, 0.25m, 0.15m, 0.05m, 0.20m],
            ["ai-engineer"] = [0.30m, 0.25m, 0.15m, 0.05m, 0.25m],
            ["cloud-solutions-architect"] = [0.30m, 0.30m, 0.15m, 0.05m, 0.20m],
            ["data-engineer"] = [0.30m, 0.25m, 0.15m, 0.05m, 0.25m],
            ["engineering-manager"] = [0.15m, 0.15m, 0.25m, 0.10m, 0.35m],
            ["ml-platform-engineer"] = [0.30m, 0.30m, 0.15m, 0.05m, 0.20m],
            ["platform-sre-engineer"] = [0.35m, 0.25m, 0.15m, 0.05m, 0.20m],
            ["security-engineer"] = [0.35m, 0.25m, 0.15m, 0.05m, 0.20m],
            ["forward-deployed-ai-engineer"] = [0.25m, 0.20m, 0.20m, 0.05m, 0.30m],
            ["data-scientist"] = [0.30m, 0.30m, 0.15m, 0.05m, 0.20m],
            ["full-stack-product-engineer"] = [0.25m, 0.25m, 0.15m, 0.05m, 0.30m],
        };
        // These profiles started on rubric version 2, so no version 1 rubric exists for them.
        string[] firstVersionIsCurrent = ["full-stack-product-engineer", "data-scientist", "forward-deployed-ai-engineer"];
        var currentKeys = currentWeights.Keys.Where(key => key != "dotnet-backend-engineer" && key != "ai-engineer").ToHashSet(StringComparer.Ordinal);

        foreach (var file in set.Files)
        {
            var isCurrent = (file.Content.ProfileKey == "dotnet-backend-engineer" && file.Content.Version == 3)
                || (file.Content.ProfileKey == "ai-engineer" && file.Content.Version == 2)
                || (currentKeys.Contains(file.Content.ProfileKey) && file.Content.Version >= 2)
                || firstVersionIsCurrent.Contains(file.Content.ProfileKey);
            Assert.Equal(expectedKeys, file.Content.Rubric.Dimensions.Select(dimension => dimension.Key));

            if (isCurrent)
            {
                Assert.Equal("2", file.Content.Rubric.RubricVersion);
                Assert.Equal(currentWeights[file.Content.ProfileKey], file.Content.Rubric.Dimensions.Select(dimension => dimension.Weight));
            }
            else
            {
                Assert.Equal("1", file.Content.Rubric.RubricVersion);
                Assert.Equal(legacyWeights, file.Content.Rubric.Dimensions.Select(dimension => dimension.Weight));
            }
        }

        var emRubric = Latest(set, "engineering-manager").Content.Rubric.Dimensions;
        Assert.Equal(
            ["Technical & Product Judgment", "Depth of Reasoning", "Communication & Stakeholder Influence", "Decisiveness & Accountability", "People & Delivery Outcomes"],
            emRubric.Select(dimension => dimension.DisplayName));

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
        Assert.Equal([new CodingCapability("python", "static-review", true, false)], ai);
        foreach (var profileKey in new[]
        {
            "cloud-solutions-architect",
            "data-engineer",
            "ml-platform-engineer",
            "platform-sre-engineer",
            "security-engineer",
        })
        {
            Assert.Equal(
                [new CodingCapability("python", "static-review", true, false)],
                Latest(set, profileKey).Content.CodingCapabilities);
        }

        Assert.Equal(
            [new CodingCapability("csharp", "static-review", true, false)],
            Latest(set, "full-stack-product-engineer").Content.CodingCapabilities);

        Assert.Equal(
            [new CodingCapability("python", "static-review", true, false)],
            Latest(set, "data-scientist").Content.CodingCapabilities);

        Assert.Equal(
            [new CodingCapability("python", "static-review", true, false)],
            Latest(set, "forward-deployed-ai-engineer").Content.CodingCapabilities);

        Assert.Empty(Latest(set, "engineering-manager").Content.CodingCapabilities);
    }

    [Fact]
    public void Priority_profiles_have_refreshed_content_and_weights()
    {
        var set = Load();
        var dotnetV2 = set.Files.Single(file => file.Content.ProfileKey == "dotnet-backend-engineer" && file.Content.Version == 2).Content;
        var dotnetV3 = Latest(set, "dotnet-backend-engineer").Content;
        var aiV1 = set.Files.Single(file => file.Content.ProfileKey == "ai-engineer" && file.Content.Version == 1).Content;
        var aiV2 = Latest(set, "ai-engineer").Content;

        Assert.Equal(3, dotnetV3.Version);
        Assert.Equal(19, dotnetV3.Competencies.Count);
        Assert.Equal(2, aiV2.Version);
        Assert.Equal(22, aiV2.Competencies.Count);

        Assert.Equal(
            new[]
            {
                ("dotnet.azure-services", "Azure services for .NET workloads", "Cloud, observability, performance, and reliability"),
            },
            dotnetV3.Competencies.Where(competency => competency.Key == "dotnet.azure-services")
                .Select(competency => (competency.Key, competency.DisplayName, competency.Category)));
        Assert.Equal(
            ["ai.mcp-agent-protocols", "ai.agent-evaluation", "ai.multimodal-systems", "ai.cloud-ai-platforms"],
            aiV2.Competencies.TakeLast(4).Select(competency => competency.Key));
        Assert.Equal(
            "Builds a deployment pipeline with environment-specific configuration and secrets, and chooses an Azure compute model (App Service, Container Apps, Functions or AKS) for a service.",
            dotnetV3.Competencies.Single(competency => competency.Key == "dotnet.cloud-deployment").LevelExpectations["mid"]);

        Assert.Equal(1m, dotnetV3.Competencies.Sum(competency => competency.CoverageWeight));
        Assert.Equal(1m, aiV2.Competencies.Sum(competency => competency.CoverageWeight));
        Assert.Equal(0.06m, dotnetV3.Competencies.Single(competency => competency.Key == "dotnet.azure-services").CoverageWeight);
        Assert.All(
            aiV2.Competencies.TakeLast(4),
            competency => Assert.Equal(0.04m, competency.CoverageWeight));

        foreach (var previous in dotnetV2.Competencies)
        {
            var current = dotnetV3.Competencies.Single(competency => competency.Key == previous.Key);
            Assert.Equal(previous.Category, current.Category);
            Assert.Equal(previous.DisplayName, current.DisplayName);
            Assert.Equal(previous.Description, current.Description);
        }

        foreach (var previous in aiV1.Competencies)
        {
            var current = aiV2.Competencies.Single(competency => competency.Key == previous.Key);
            Assert.Equal(previous.Category, current.Category);
            Assert.Equal(previous.DisplayName, current.DisplayName);
            Assert.Equal(previous.Description, current.Description);
        }

        Assert.Equal(3, aiV2.Competencies.Single(competency => competency.Key == "ai.python-engineering").ScenarioSeeds.Count);

        var dotnetFile = set.Files.Single(file => file.Content.ProfileKey == "dotnet-backend-engineer" && file.Content.Version == 3);
        var aiFile = set.Files.Single(file => file.Content.ProfileKey == "ai-engineer" && file.Content.Version == 2);
        AssertShare(dotnetFile, "junior", "concept", 0.25m);
        AssertShare(dotnetFile, "junior", "codeWriting", 0.25m);
        AssertShare(dotnetFile, "mid", "codeWriting", 0.20m);
        AssertShare(dotnetFile, "senior", "codeWriting", 0.15m);
        AssertShare(dotnetFile, "senior", "codeReading", 0.20m);
        AssertShare(dotnetFile, "architect", "concept", 0.10m);
        AssertShare(dotnetFile, "architect", "codeReading", 0.15m);
        AssertShare(dotnetFile, "architect", "codeWriting", 0.10m);
        AssertShare(aiFile, "junior", "concept", 0.35m);
        AssertShare(aiFile, "junior", "codeWriting", 0.20m);
        AssertShare(aiFile, "mid", "codeWriting", 0.15m);
        AssertShare(aiFile, "senior", "scenarioDesign", 0.40m);
        AssertShare(aiFile, "architect", "scenarioDesign", 0.55m);
        AssertShare(aiFile, "architect", "codeWriting", 0.10m);
        foreach (var file in new[] { dotnetFile, aiFile })
        {
            foreach (var level in file.Content.QuestionTypeMix.Keys)
            {
                Assert.Equal(1m, file.Content.QuestionTypeMix[level].Values.Sum());
            }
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
            var v1 = set.Files.Single(file => file.Content.ProfileKey == profileKey && file.Content.Version == 1).Content;
            var v2 = set.Files.Single(file => file.Content.ProfileKey == profileKey && file.Content.Version == 2).Content;
            var v3 = set.Files.Single(file => file.Content.ProfileKey == profileKey && file.Content.Version == 3).Content;
            var v4 = set.Files.Single(file => file.Content.ProfileKey == profileKey && file.Content.Version == 4).Content;
            var v5 = set.Files.Single(file => file.Content.ProfileKey == profileKey && file.Content.Version == 5).Content;
            var v6 = Latest(set, profileKey).Content;

            Assert.Equal("1", v1.Rubric.RubricVersion);
            Assert.Equal(18, v1.Competencies.Count);
            Assert.Equal(6, v1.Competencies.Select(competency => competency.Category).Distinct().Count());
            Assert.All(
                v1.Competencies.GroupBy(competency => competency.Category),
                group => Assert.Equal(3, group.Count()));
            Assert.Equal(1m, v1.Competencies.Sum(competency => competency.CoverageWeight));

            Assert.Equal(2, v2.Version);
            Assert.Equal(19, v2.Competencies.Count);
            Assert.Equal(6, v2.Competencies.Select(competency => competency.Category).Distinct().Count());
            Assert.All(
                v2.Competencies.GroupBy(competency => competency.Category),
                group => Assert.InRange(group.Count(), 2, 4));
            Assert.Equal(1m, v2.Competencies.Sum(competency => competency.CoverageWeight));

            Assert.Equal(3, v3.Version);
            Assert.Equal(20, v3.Competencies.Count);
            Assert.Equal(6, v3.Competencies.Select(competency => competency.Category).Distinct().Count());
            Assert.All(
                v3.Competencies.GroupBy(competency => competency.Category),
                group => Assert.InRange(group.Count(), 2, 4));
            Assert.Equal(1m, v3.Competencies.Sum(competency => competency.CoverageWeight));

            Assert.Equal(4, v4.Version);
            Assert.Equal(21, v4.Competencies.Count);
            Assert.Equal(6, v4.Competencies.Select(competency => competency.Category).Distinct().Count());
            Assert.All(
                v4.Competencies.GroupBy(competency => competency.Category),
                group => Assert.InRange(group.Count(), 2, 4));
            Assert.Equal(1m, v4.Competencies.Sum(competency => competency.CoverageWeight));

            Assert.Equal(5, v5.Version);
            Assert.Equal(22, v5.Competencies.Count);
            Assert.Equal(6, v5.Competencies.Select(competency => competency.Category).Distinct().Count());
            Assert.All(
                v5.Competencies.GroupBy(competency => competency.Category),
                group => Assert.InRange(group.Count(), 2, 4));
            Assert.Equal(1m, v5.Competencies.Sum(competency => competency.CoverageWeight));

            Assert.Equal(6, v6.Version);
            Assert.Equal(profileKey == "engineering-manager" ? 23 : 22, v6.Competencies.Count);
            Assert.Equal(6, v6.Competencies.Select(competency => competency.Category).Distinct().Count());
            Assert.All(
                v6.Competencies.GroupBy(competency => competency.Category),
                group => Assert.InRange(group.Count(), 2, 4));
            Assert.Equal(1m, v6.Competencies.Sum(competency => competency.CoverageWeight));
        }
    }

    [Fact]
    public void Parity_profiles_v2_add_competencies_and_preserve_v1_fields()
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
        var newKeys = new Dictionary<string, string>
        {
            ["cloud-solutions-architect"] = "cloud.ai-agent-landing-zone",
            ["data-engineer"] = "data.data-contracts-mesh",
            ["engineering-manager"] = "engineering.ai-augmented-org-design",
            ["ml-platform-engineer"] = "ml.agent-runtime-platform",
            ["platform-sre-engineer"] = "platform.ai-agent-operations",
            ["security-engineer"] = "security.ai-agent-supply-chain",
        };

        var v5Keys = new Dictionary<string, string>
        {
            ["cloud-solutions-architect"] = "cloud.confidential-computing-sovereignty",
            ["data-engineer"] = "data.warehouse-finops-governance",
            ["engineering-manager"] = "engineering.crisis-communication-board",
            ["ml-platform-engineer"] = "ml.ai-regulatory-compliance-audit",
            ["platform-sre-engineer"] = "platform.chaos-resilience-program",
            ["security-engineer"] = "security.board-risk-investment",
        };
        var v4Keys = new Dictionary<string, string>
        {
            ["cloud-solutions-architect"] = "cloud.sustainability-cost-design",
            ["data-engineer"] = "data.data-product-strategy",
            ["engineering-manager"] = "engineering.human-ai-collaboration",
            ["ml-platform-engineer"] = "ml.inference-finops",
            ["platform-sre-engineer"] = "platform.multi-cloud-edge-resilience",
            ["security-engineer"] = "security.post-quantum-migration",
        };
        var v3Keys = new Dictionary<string, string>
        {
            ["cloud-solutions-architect"] = "cloud.multi-region-ai-resilience",
            ["data-engineer"] = "data.streaming-late-data-reconciliation",
            ["engineering-manager"] = "engineering.ai-portfolio-investment",
            ["ml-platform-engineer"] = "ml.eval-driven-release-gates",
            ["platform-sre-engineer"] = "platform.model-gateway-reliability",
            ["security-engineer"] = "security.ai-model-integrity",
        };
        foreach (var profileKey in researched)
        {
            var v1 = set.Files.Single(file => file.Content.ProfileKey == profileKey && file.Content.Version == 1).Content;
            var v2 = set.Files.Single(file => file.Content.ProfileKey == profileKey && file.Content.Version == 2).Content;
            var v3 = set.Files.Single(file => file.Content.ProfileKey == profileKey && file.Content.Version == 3).Content;
            var v4 = set.Files.Single(file => file.Content.ProfileKey == profileKey && file.Content.Version == 4).Content;
            var v5 = set.Files.Single(file => file.Content.ProfileKey == profileKey && file.Content.Version == 5).Content;
            var v6 = Latest(set, profileKey).Content;

            Assert.Equal(v1.DisplayName, v2.DisplayName);
            Assert.Equal(v1.Description, v2.Description);
            Assert.False(string.IsNullOrWhiteSpace(v2.ChangeNotes));
            Assert.Empty(v2.CodingCapabilities);
            var added = v2.Competencies.Single(competency => competency.Key == newKeys[profileKey]);
            Assert.Equal(0.05m, added.CoverageWeight);
            Assert.Equal(4, added.LevelExpectations.Count);
            Assert.All(added.LevelExpectations.Values, value => Assert.False(string.IsNullOrWhiteSpace(value)));
            Assert.Equal(3, added.ScenarioSeeds.Count);

            for (var index = 0; index < v1.Competencies.Count; index++)
            {
                var before = v1.Competencies[index];
                var after = v2.Competencies[index];
                Assert.Equal(before.Key, after.Key);
                Assert.Equal(before.Category, after.Category);
                Assert.Equal(before.DisplayName, after.DisplayName);
                Assert.Equal(before.Description, after.Description);
                Assert.Equal(before.LevelExpectations, after.LevelExpectations);
                Assert.Equal(before.Skills, after.Skills);
                Assert.Equal(before.ScenarioSeeds, after.ScenarioSeeds);
                var expectedWeight = index < 5 ? before.CoverageWeight - 0.01m : before.CoverageWeight;
                Assert.Equal(expectedWeight, after.CoverageWeight);
            }

            if (profileKey == "engineering-manager")
            {
                Assert.Equal(5, v2.QuestionTypeMix["mid"].Count);
                Assert.Equal(0.45m, v2.QuestionTypeMix["mid"]["behavioral"]);
            }
            else
            {
                foreach (var level in v1.QuestionTypeMix.Keys)
                {
                    Assert.Equal(v1.QuestionTypeMix[level], v2.QuestionTypeMix[level]);
                }
            }

            Assert.Equal(3, v3.Version);
            Assert.False(string.IsNullOrWhiteSpace(v3.ChangeNotes));
            Assert.Equal(20, v3.Competencies.Count);
            for (var index = 0; index < v2.Competencies.Count; index++)
            {
                var before = v2.Competencies[index];
                var after = v3.Competencies[index];
                Assert.Equal(before.Key, after.Key);
                Assert.Equal(before.Category, after.Category);
                Assert.Equal(before.DisplayName, after.DisplayName);
                Assert.Equal(before.Description, after.Description);
                Assert.Equal(before.LevelExpectations, after.LevelExpectations);
                Assert.Equal(before.Skills, after.Skills);
                Assert.Equal(before.ScenarioSeeds, after.ScenarioSeeds);
                var expectedWeight = index < 5 ? before.CoverageWeight - 0.01m : before.CoverageWeight;
                Assert.Equal(expectedWeight, after.CoverageWeight);
            }

            var addedV3 = v3.Competencies.Single(competency => competency.Key == v3Keys[profileKey]);
            Assert.Equal(0.05m, addedV3.CoverageWeight);
            Assert.Equal(4, addedV3.LevelExpectations.Count);
            Assert.All(addedV3.LevelExpectations.Values, value => Assert.False(string.IsNullOrWhiteSpace(value)));
            Assert.Equal(3, addedV3.ScenarioSeeds.Count);
            if (profileKey == "engineering-manager")
            {
                Assert.Equal(3, v3.QuestionTypeMix["mid"].Count);
                Assert.Equal(0.55m, v3.QuestionTypeMix["mid"]["behavioral"]);
                Assert.False(v3.QuestionTypeMix["mid"].ContainsKey("codeReading"));
                Assert.False(v3.QuestionTypeMix["mid"].ContainsKey("diagnoseDebug"));
            }
            else
            {
                foreach (var level in v2.QuestionTypeMix.Keys)
                {
                    Assert.Equal(v2.QuestionTypeMix[level], v3.QuestionTypeMix[level]);
                }
            }

            Assert.Equal(4, v4.Version);
            Assert.False(string.IsNullOrWhiteSpace(v4.ChangeNotes));
            Assert.Equal(21, v4.Competencies.Count);
            for (var index = 0; index < v3.Competencies.Count; index++)
            {
                var before = v3.Competencies[index];
                var after = v4.Competencies[index];
                Assert.Equal(before.Key, after.Key);
                Assert.Equal(before.Category, after.Category);
                Assert.Equal(before.DisplayName, after.DisplayName);
                Assert.Equal(before.Description, after.Description);
                Assert.Equal(before.LevelExpectations, after.LevelExpectations);
                Assert.Equal(before.Skills, after.Skills);
                Assert.Equal(before.ScenarioSeeds, after.ScenarioSeeds);
                var expectedWeight = index < 5 ? before.CoverageWeight - 0.01m : before.CoverageWeight;
                Assert.Equal(expectedWeight, after.CoverageWeight);
            }

            var addedV4 = v4.Competencies.Single(competency => competency.Key == v4Keys[profileKey]);
            Assert.Equal(0.05m, addedV4.CoverageWeight);
            Assert.Equal(4, addedV4.LevelExpectations.Count);
            Assert.All(addedV4.LevelExpectations.Values, value => Assert.False(string.IsNullOrWhiteSpace(value)));
            Assert.Equal(3, addedV4.ScenarioSeeds.Count);
            foreach (var level in v3.QuestionTypeMix.Keys)
            {
                Assert.Equal(v3.QuestionTypeMix[level], v4.QuestionTypeMix[level]);
            }

            Assert.Equal(5, v5.Version);
            Assert.False(string.IsNullOrWhiteSpace(v5.ChangeNotes));
            Assert.Equal(22, v5.Competencies.Count);
            for (var index = 0; index < v4.Competencies.Count; index++)
            {
                var before = v4.Competencies[index];
                var after = v5.Competencies[index];
                Assert.Equal(before.Key, after.Key);
                Assert.Equal(before.Category, after.Category);
                Assert.Equal(before.DisplayName, after.DisplayName);
                Assert.Equal(before.Description, after.Description);
                Assert.Equal(before.LevelExpectations, after.LevelExpectations);
                Assert.Equal(before.Skills, after.Skills);
                Assert.Equal(before.ScenarioSeeds, after.ScenarioSeeds);
                var expectedWeight = index < 5 ? before.CoverageWeight - 0.01m : before.CoverageWeight;
                Assert.Equal(expectedWeight, after.CoverageWeight);
            }

            var addedV5 = v5.Competencies.Single(competency => competency.Key == v5Keys[profileKey]);
            Assert.Equal(0.05m, addedV5.CoverageWeight);
            Assert.Equal(4, addedV5.LevelExpectations.Count);
            Assert.All(addedV5.LevelExpectations.Values, value => Assert.False(string.IsNullOrWhiteSpace(value)));
            Assert.Equal(3, addedV5.ScenarioSeeds.Count);
            foreach (var level in v4.QuestionTypeMix.Keys)
            {
                Assert.Equal(v4.QuestionTypeMix[level], v5.QuestionTypeMix[level]);
            }

            Assert.Equal(6, v6.Version);
            Assert.False(string.IsNullOrWhiteSpace(v6.ChangeNotes));
            if (profileKey == "engineering-manager")
            {
                Assert.Equal(23, v6.Competencies.Count);
                for (var index = 0; index < v5.Competencies.Count; index++)
                {
                    var before = v5.Competencies[index];
                    var after = v6.Competencies[index];
                    Assert.Equal(before.Key, after.Key);
                    Assert.Equal(before.Category, after.Category);
                    Assert.Equal(before.DisplayName, after.DisplayName);
                    Assert.Equal(before.Description, after.Description);
                    Assert.Equal(before.LevelExpectations, after.LevelExpectations);
                    Assert.Equal(before.Skills, after.Skills);
                    Assert.Equal(before.ScenarioSeeds, after.ScenarioSeeds);
                    var expectedWeight = index < 5 ? before.CoverageWeight - 0.01m : before.CoverageWeight;
                    Assert.Equal(expectedWeight, after.CoverageWeight);
                }

                var addedV6 = v6.Competencies.Single(
                    competency => competency.Key == "engineering.delivery-forecasting-risk");
                Assert.Equal(0.05m, addedV6.CoverageWeight);
                Assert.Equal("Delivery and execution", addedV6.Category);
                Assert.Equal(4, addedV6.LevelExpectations.Count);
                Assert.All(addedV6.LevelExpectations.Values, value => Assert.False(string.IsNullOrWhiteSpace(value)));
                Assert.Equal(3, addedV6.ScenarioSeeds.Count);
                Assert.Empty(v6.CodingCapabilities);
                foreach (var level in v5.QuestionTypeMix.Keys)
                {
                    Assert.Equal(v5.QuestionTypeMix[level], v6.QuestionTypeMix[level]);
                }
            }
            else
            {
                Assert.Equal(22, v6.Competencies.Count);
                for (var index = 0; index < v5.Competencies.Count; index++)
                {
                    var before = v5.Competencies[index];
                    var after = v6.Competencies[index];
                    Assert.Equal(before.Key, after.Key);
                    Assert.Equal(before.Category, after.Category);
                    Assert.Equal(before.DisplayName, after.DisplayName);
                    Assert.Equal(before.Description, after.Description);
                    Assert.Equal(before.LevelExpectations, after.LevelExpectations);
                    Assert.Equal(before.Skills, after.Skills);
                    Assert.Equal(before.ScenarioSeeds, after.ScenarioSeeds);
                    Assert.Equal(before.CoverageWeight, after.CoverageWeight);
                }

                Assert.Equal(
                    [new CodingCapability("python", "static-review", true, false)],
                    v6.CodingCapabilities);
                foreach (var level in v5.QuestionTypeMix.Keys)
                {
                    Assert.Equal(v5.QuestionTypeMix[level]["concept"] - 0.05m, v6.QuestionTypeMix[level]["concept"]);
                    Assert.Equal(
                        v5.QuestionTypeMix[level]["scenarioDesign"] - 0.05m,
                        v6.QuestionTypeMix[level]["scenarioDesign"]);
                    Assert.Equal(v5.QuestionTypeMix[level]["diagnoseDebug"], v6.QuestionTypeMix[level]["diagnoseDebug"]);
                    Assert.Equal(v5.QuestionTypeMix[level]["codeReading"], v6.QuestionTypeMix[level]["codeReading"]);
                    Assert.Equal(0.10m, v6.QuestionTypeMix[level]["codeWriting"]);
                    Assert.Equal(1m, v6.QuestionTypeMix[level].Values.Sum());
                }
            }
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
