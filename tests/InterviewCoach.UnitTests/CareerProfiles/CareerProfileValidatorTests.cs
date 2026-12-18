using System.Text.Json.Nodes;
using InterviewCoach.Infrastructure.CareerProfiles;

namespace InterviewCoach.UnitTests.CareerProfiles;

public sealed class CareerProfileValidatorTests
{
    private const string RelativePath = "dotnet-backend-engineer/v1.json";

    private static readonly IReadOnlySet<string> SkillKeys = RealSkillKeys();

    [Fact]
    public void Real_file_has_no_violations()
    {
        var violations = CareerProfileValidator.ValidateVersion(RealJson(), RelativePath, SkillKeys, out var content);

        Assert.Empty(violations);
        Assert.NotNull(content);
        Assert.Equal("dotnet-backend-engineer", content.ProfileKey);
    }

    [Fact]
    public void Real_v2_file_has_no_violations()
    {
        var violations = CareerProfileValidator.ValidateVersion(
            RealV2Json(),
            "dotnet-backend-engineer/v2.json",
            SkillKeys,
            out var content);

        Assert.Empty(violations);
        Assert.NotNull(content);
        Assert.Equal(2, content.Version);
        Assert.Equal(5, content.QuestionTypeMix["mid"].Count);
    }

    [Fact]
    public void Real_v3_and_ai_v2_files_have_no_violations()
    {
        var dotnetViolations = CareerProfileValidator.ValidateVersion(
            File.ReadAllText(Path.Combine(RepoPaths.CareerProfileContent, "dotnet-backend-engineer", "v3.json")),
            "dotnet-backend-engineer/v3.json",
            SkillKeys,
            out var dotnet);
        var aiViolations = CareerProfileValidator.ValidateVersion(
            File.ReadAllText(Path.Combine(RepoPaths.CareerProfileContent, "ai-engineer", "v2.json")),
            "ai-engineer/v2.json",
            SkillKeys,
            out var ai);

        Assert.Empty(dotnetViolations);
        Assert.Empty(aiViolations);
        Assert.Equal(3, dotnet!.Version);
        Assert.Equal(2, ai!.Version);
    }

    [Fact]
    public void Code_writing_is_accepted_when_shares_sum_to_one()
    {
        var violations = ValidateV2(root =>
        {
            root["questionTypeMix"]!["mid"]!["concept"] = 0.30m;
            root["questionTypeMix"]!["mid"]!["codeWriting"] = 0.10m;
        });

        Assert.Empty(violations);
    }

    [Fact]
    public void Code_writing_requires_a_supported_static_review_capability()
    {
        var violations = ValidateV2(root => root["codingCapabilities"] = new JsonArray());

        Assert.Contains(violations, violation => violation.Path == "$.questionTypeMix.mid.codeWriting");
    }

    [Fact]
    public void Python_static_review_capability_satisfies_code_writing()
    {
        var violations = ValidateV2(root =>
            root["codingCapabilities"] = new JsonArray(
                new JsonObject
                {
                    ["language"] = "python",
                    ["editorMode"] = "static-review",
                    ["staticReview"] = true,
                    ["execution"] = false,
                }));

        Assert.Empty(violations);
    }

    [Fact]
    public void Unsupported_coding_language_is_rejected()
    {
        var violations = ValidateV2(root => root["codingCapabilities"]![0]!["language"] = "ruby");

        Assert.Contains(violations, violation => violation.Path == "$.codingCapabilities[0].language");
        Assert.Contains(violations, violation => violation.Path == "$.questionTypeMix.mid.codeWriting");
    }

    [Fact]
    public void Three_key_mix_without_optional_question_types_is_accepted()
    {
        var violations = ValidateV2(root =>
        {
            root["questionTypeMix"]!["mid"] = new JsonObject
            {
                ["concept"] = 0.30m,
                ["scenarioDesign"] = 0.20m,
                ["behavioral"] = 0.50m,
            };
        });

        Assert.Empty(violations);
    }

    [Fact]
    public void Optional_question_type_shares_are_validated_when_present()
    {
        var invalid = ValidateV2(root => root["questionTypeMix"]!["mid"]!["codeReading"] = 1m);
        Assert.Contains(invalid, violation => violation.Path == "$.questionTypeMix.mid.codeReading");

        var sum = ValidateV2(root => root["questionTypeMix"]!["mid"]!["diagnoseDebug"] = 0.10m);
        Assert.Contains(sum, violation => violation.Path == "$.questionTypeMix.mid");
    }

    [Fact]
    public void Behavioral_share_is_accepted_when_shares_sum_to_one()
    {
        var violations = ValidateV2(root =>
        {
            root["questionTypeMix"]!["mid"]!["concept"] = 0.10m;
            root["questionTypeMix"]!["mid"]!["behavioral"] = 0.10m;
        });

        Assert.Empty(violations);
    }

    [Fact]
    public void Behavioral_share_must_be_less_than_one()
    {
        var violations = ValidateV2(root =>
        {
            root["questionTypeMix"]!["mid"]!["concept"] = 0m;
            root["questionTypeMix"]!["mid"]!["scenarioDesign"] = 0m;
            root["questionTypeMix"]!["mid"]!["diagnoseDebug"] = 0m;
            root["questionTypeMix"]!["mid"]!["codeReading"] = 0m;
            root["questionTypeMix"]!["mid"]!["codeWriting"] = 0m;
            root["questionTypeMix"]!["mid"]!["behavioral"] = 1m;
        });

        Assert.Contains(violations, violation => violation.Path == "$.questionTypeMix.mid.behavioral");
    }

    [Fact]
    public void Behavioral_share_is_included_in_level_sum()
    {
        var violations = ValidateV2(root => root["questionTypeMix"]!["mid"]!["behavioral"] = 0.10m);

        Assert.Contains(violations, violation => violation.Path == "$.questionTypeMix.mid");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1.2)]
    public void Code_writing_share_must_be_less_than_one(decimal share)
    {
        var violations = ValidateV2(root =>
        {
            root["questionTypeMix"]!["mid"]!["concept"] = 0m;
            root["questionTypeMix"]!["mid"]!["scenarioDesign"] = 0m;
            root["questionTypeMix"]!["mid"]!["diagnoseDebug"] = 0m;
            root["questionTypeMix"]!["mid"]!["codeReading"] = 0m;
            root["questionTypeMix"]!["mid"]!["codeWriting"] = share;
        });

        Assert.Contains(violations, violation => violation.Path == "$.questionTypeMix.mid.codeWriting");
    }

    [Fact]
    public void Code_writing_share_sum_is_validated()
    {
        var violations = ValidateV2(root => root["questionTypeMix"]!["mid"]!["codeWriting"] = 0.25m);

        Assert.Contains(violations, violation => violation.Path == "$.questionTypeMix.mid");
    }

    [Fact]
    public void Rule1_unknown_field()
    {
        var violations = Violations(root => root["extra"] = 1);

        Assert.Contains(violations, violation => violation.Path == "$.extra");
    }

    [Fact]
    public void Rule1_missing_field()
    {
        var violations = Violations(root => root.Remove("rubric"));

        Assert.Contains(violations, violation => violation.Path == "$" && violation.Message.Contains("rubric"));
    }

    [Fact]
    public void Rule1_wrong_type()
    {
        var violations = Violations(root => root["version"] = "1");

        Assert.Contains(violations, violation => violation.Path == "$.version");
    }

    [Fact]
    public void Rule2_profile_key_differs_from_directory()
    {
        var violations = Violations(root => root["profileKey"] = "dotnet-backend");

        Assert.Contains(violations, violation => violation.Path == "$.profileKey");
    }

    [Fact]
    public void Rule2_version_differs_from_file_name()
    {
        var violations = Violations(root => root["version"] = 2);

        Assert.Contains(violations, violation => violation.Path == "$.version");
    }

    [Fact]
    public void Rule_version_non_integer_is_reported()
    {
        var violations = Violations(root => root["version"] = 1.0m);

        Assert.Contains(
            violations,
            violation => violation.Path == "$.version" && violation.Message.Contains("positive integer"));
    }

    [Fact]
    public void Rule3_duplicate_competency_key()
    {
        var violations = Violations(root =>
        {
            var competencies = root["competencies"]!.AsArray();
            competencies[1]!["key"] = competencies[0]!["key"]!.GetValue<string>();
        });

        Assert.Contains(violations, violation => violation.Path == "$.competencies[1].key");
    }

    [Fact]
    public void Rule3_wrong_prefix()
    {
        var violations = Violations(root => root["competencies"]![0]!["key"] = "ai.thing");

        Assert.Contains(violations, violation => violation.Path == "$.competencies[0].key");
    }

    [Fact]
    public void Rule3_wrong_prefix_and_invalid_character_report_two_violations()
    {
        var violations = Violations(root => root["competencies"]![0]!["key"] = "ai.thing!");

        Assert.Equal(
            2,
            violations.Count(violation => violation.Path == "$.competencies[0].key"));
    }

    [Fact]
    public void Rule4_weights_do_not_sum_to_one()
    {
        var violations = Violations(root =>
        {
            var competency = root["competencies"]![0]!;
            competency["coverageWeight"] = competency["coverageWeight"]!.GetValue<decimal>() + 0.01m;
        });

        Assert.Contains(violations, violation => violation.Path == "$.competencies");
    }

    [Fact]
    public void Rule4_weight_out_of_range()
    {
        var violations = Violations(root =>
        {
            var competencies = root["competencies"]!.AsArray();
            var firstWeight = competencies[0]!["coverageWeight"]!.GetValue<decimal>();
            competencies[0]!["coverageWeight"] = 0m;
            competencies[1]!["coverageWeight"] = competencies[1]!["coverageWeight"]!.GetValue<decimal>() + firstWeight;
        });

        Assert.Contains(violations, violation => violation.Path == "$.competencies[0].coverageWeight");
    }

    [Fact]
    public void Rule5_empty_level_expectation()
    {
        var violations = Violations(root => root["competencies"]![0]!["levelExpectations"]!["mid"] = "");

        Assert.Contains(violations, violation => violation.Path == "$.competencies[0].levelExpectations.mid");
    }

    [Fact]
    public void Rule5_duplicate_skill()
    {
        var violations = Violations(root =>
        {
            var skills = root["competencies"]![0]!["skills"]!.AsArray();
            skills[1]!["key"] = skills[0]!["key"]!.GetValue<string>();
        });

        Assert.Contains(violations, violation => violation.Path == "$.competencies[0].skills[1].key");
    }

    [Fact]
    public void Rule5_no_scenario_seeds()
    {
        var violations = Violations(root => root["competencies"]![0]!["scenarioSeeds"] = new JsonArray());

        Assert.Contains(violations, violation => violation.Path == "$.competencies[0].scenarioSeeds");
    }

    [Fact]
    public void Rule6_unknown_skill()
    {
        var violations = Violations(root => root["competencies"]![0]!["skills"]![0]!["key"] = "no-such-skill");

        Assert.Contains(violations, violation => violation.Path == "$.competencies[0].skills[0].key");
    }

    [Fact]
    public void Rule7_mix_does_not_sum_to_one()
    {
        var violations = Violations(root => root["questionTypeMix"]!["senior"]!["concept"] = 0.35m);

        Assert.Contains(violations, violation => violation.Path == "$.questionTypeMix.senior");
    }

    [Fact]
    public void Rule8_rubric_weights_do_not_sum_to_one()
    {
        var violations = Violations(root => root["rubric"]!["dimensions"]![0]!["weight"] = 0.30m);

        Assert.Contains(violations, violation => violation.Path == "$.rubric.dimensions");
    }

    [Fact]
    public void Rule8_duplicate_dimension_key()
    {
        var violations = Violations(root =>
        {
            var dimensions = root["rubric"]!["dimensions"]!.AsArray();
            dimensions[1]!["key"] = dimensions[0]!["key"]!.GetValue<string>();
        });

        Assert.Contains(violations, violation => violation.Path == "$.rubric.dimensions[1].key");
    }

    [Fact]
    public void Rule9_rubric_version_too_long()
    {
        var violations = Violations(root => root["rubric"]!["rubricVersion"] = new string('a', 41));

        Assert.Contains(violations, violation => violation.Path == "$.rubric.rubricVersion");
    }

    [Fact]
    public void Rubric_dimension_key_empty()
    {
        var violations = Violations(root => root["rubric"]!["dimensions"]![0]!["key"] = " ");

        Assert.Contains(violations, violation => violation.Path == "$.rubric.dimensions[0].key");
    }

    [Fact]
    public void Rule10_too_many_decimals()
    {
        var violations = Violations(root =>
        {
            var competencies = root["competencies"]!.AsArray();
            competencies[0]!["coverageWeight"] = competencies[0]!["coverageWeight"]!.GetValue<decimal>() + 0.000001m;
            competencies[1]!["coverageWeight"] = competencies[1]!["coverageWeight"]!.GetValue<decimal>() - 0.000001m;
        });

        Assert.Contains(violations, violation => violation.Path == "$.competencies[0].coverageWeight");
    }

    [Fact]
    public void Rule11_display_name_too_long()
    {
        var violations = Violations(root => root["competencies"]![0]!["displayName"] = new string('a', 161));

        Assert.Contains(violations, violation => violation.Path == "$.competencies[0].displayName");
    }

    [Fact]
    public void Rule11_profile_display_name_too_long()
    {
        var violations = Violations(root => root["displayName"] = new string('a', 161));

        Assert.Contains(violations, violation => violation.Path == "$.displayName");
    }

    [Fact]
    public void Rule11_profile_display_name_empty()
    {
        var violations = Violations(root => root["displayName"] = "");

        Assert.Contains(violations, violation => violation.Path == "$.displayName");
    }

    [Fact]
    public void Rule12_execution_capability()
    {
        var violations = Violations(root => root["codingCapabilities"]![0]!["execution"] = true);

        Assert.Contains(violations, violation => violation.Path == "$.codingCapabilities[0].execution");
    }

    [Fact]
    public void Skills_duplicate_key()
    {
        const string json = """
            [
              { "key": "one", "displayName": "One", "category": "Test" },
              { "key": "one", "displayName": "Another", "category": "Test" }
            ]
            """;

        var violations = CareerProfileValidator.ValidateSkills(json, out _);

        Assert.Contains(violations, violation => violation.Path == "$[1].key");
    }

    [Fact]
    public void Skills_key_not_kebab_case()
    {
        const string json = """[{ "key": "SQL_Index", "displayName": "Indexing", "category": "Data" }]""";

        var violations = CareerProfileValidator.ValidateSkills(json, out _);

        Assert.Contains(violations, violation => violation.Path == "$[0].key");
    }

    [Fact]
    public void Reports_every_violation()
    {
        var violations = Violations(root =>
        {
            root["competencies"]![0]!["key"] = "ai.thing";
            root["codingCapabilities"]![0]!["execution"] = true;
        });

        Assert.Contains(violations, violation => violation.Path == "$.competencies[0].key");
        Assert.Contains(violations, violation => violation.Path == "$.codingCapabilities[0].execution");
    }

    private static IReadOnlyList<ContentViolation> Violations(Action<JsonObject> mutate)
    {
        var root = JsonNode.Parse(RealJson())!.AsObject();
        mutate(root);

        return CareerProfileValidator.ValidateVersion(root.ToJsonString(), RelativePath, SkillKeys, out _);
    }

    private static IReadOnlyList<ContentViolation> ValidateV2(Action<JsonObject> mutate)
    {
        var root = JsonNode.Parse(RealV2Json())!.AsObject();
        mutate(root);

        return CareerProfileValidator.ValidateVersion(
            root.ToJsonString(),
            "dotnet-backend-engineer/v2.json",
            SkillKeys,
            out _);
    }

    private static string RealJson() =>
        File.ReadAllText(Path.Combine(RepoPaths.CareerProfileContent, "dotnet-backend-engineer", "v1.json"));

    private static string RealV2Json() =>
        File.ReadAllText(Path.Combine(RepoPaths.CareerProfileContent, "dotnet-backend-engineer", "v2.json"));

    private static IReadOnlySet<string> RealSkillKeys()
    {
        var json = File.ReadAllText(Path.Combine(RepoPaths.CareerProfileContent, "skills.json"));
        CareerProfileValidator.ValidateSkills(json, out var skills);

        return skills.Select(skill => skill.Key).ToHashSet(StringComparer.Ordinal);
    }
}
