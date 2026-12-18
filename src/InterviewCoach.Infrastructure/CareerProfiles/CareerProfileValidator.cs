using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Json.Schema;

namespace InterviewCoach.Infrastructure.CareerProfiles;

public static class CareerProfileValidator
{
    private const decimal SumTolerance = 0.00001m;
    private const int MaxProfileKeyLength = 80;
    private const int MaxCompetencyKeyLength = 120;
    private const int MaxSkillKeyLength = 120;
    private const int MaxRubricVersionLength = 40;
    private const int MaxDisplayNameLength = 160;
    private const int MaxCategoryLength = 120;

    private const string CodeWritingQuestionType = "codeWriting";

    private const string BehavioralQuestionType = "behavioral";

    private static readonly string[] Levels = ["junior", "mid", "senior", "architect"];

    private static readonly string[] QuestionTypes = ["concept", "scenarioDesign"];

    private static readonly string[] OptionalQuestionTypes = ["diagnoseDebug", "codeReading"];

    private static readonly string[] AnchorBands = ["1-2", "3-4", "5-6", "7-8", "9-10"];

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private static readonly JsonSchema VersionSchema = LoadSchema("career-profile-version.schema.json");

    private static readonly JsonSchema SkillsSchema = LoadSchema("skills.schema.json");

    private static readonly Regex KebabCase = new("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant);

    private static readonly Regex CompetencyKey = new("^[a-z0-9.-]+$", RegexOptions.CultureInvariant);

    private static readonly Regex VersionFileName = new("^v(\\d+)\\.json$", RegexOptions.CultureInvariant);

    public static IReadOnlyList<ContentViolation> ValidateSkills(string json, out IReadOnlyList<SkillDefinition> skills)
    {
        const string file = "skills.json";
        var violations = new List<ContentViolation>();
        skills = [];

        if (!TryParse(json, file, violations, out var node))
        {
            return violations;
        }

        violations.AddRange(SchemaErrors(file, SkillsSchema, node));
        if (violations.Count > 0)
        {
            return violations;
        }

        var parsed = JsonSerializer.Deserialize<List<SkillDefinition>>(node.ToJsonString(), SerializerOptions) ?? [];
        var keys = new HashSet<string>(StringComparer.Ordinal);

        for (var index = 0; index < parsed.Count; index++)
        {
            var skill = parsed[index];
            var path = $"$[{index}]";

            if (skill.Key.Length > MaxSkillKeyLength || !KebabCase.IsMatch(skill.Key))
            {
                Add(violations, file, $"{path}.key", $"Skill key '{skill.Key}' must be lowercase kebab-case, at most {MaxSkillKeyLength} characters.");
            }

            if (!keys.Add(skill.Key))
            {
                Add(violations, file, $"{path}.key", $"Skill key '{skill.Key}' is used more than once.");
            }

            if (string.IsNullOrWhiteSpace(skill.DisplayName) || skill.DisplayName.Length > MaxDisplayNameLength)
            {
                Add(violations, file, $"{path}.displayName", $"Display name must be non-empty and at most {MaxDisplayNameLength} characters.");
            }

            if (string.IsNullOrWhiteSpace(skill.Category) || skill.Category.Length > MaxCategoryLength)
            {
                Add(violations, file, $"{path}.category", $"Category must be non-empty and at most {MaxCategoryLength} characters.");
            }
        }

        skills = parsed;
        return violations;
    }

    public static IReadOnlyList<ContentViolation> ValidateVersion(
        string json,
        string relativePath,
        IReadOnlySet<string> skillKeys,
        out CareerProfileVersionFile? content)
    {
        content = null;
        var violations = new List<ContentViolation>();

        if (!TryParse(json, relativePath, violations, out var node))
        {
            return violations;
        }

        violations.AddRange(SchemaErrors(relativePath, VersionSchema, node));
        if (violations.Count > 0)
        {
            return violations;
        }

        // JSON Schema treats 1.0 as an integer, and huge numbers still fit "integer"; both fail deserialization.
        if (node["version"] is not JsonValue versionValue
            || !versionValue.TryGetValue<int>(out var version)
            || version < 1)
        {
            violations.Add(new ContentViolation(relativePath, "$.version", "Version must be a positive integer."));
            return violations;
        }

        var parsed = JsonSerializer.Deserialize<CareerProfileVersionFile>(node.ToJsonString(), SerializerOptions);
        if (parsed is null)
        {
            violations.Add(new ContentViolation(relativePath, "$", "The file must contain a JSON object."));
            return violations;
        }

        ValidateVersionRules(relativePath, parsed, skillKeys, violations);
        content = parsed;

        return violations;
    }

    private static void ValidateVersionRules(
        string file,
        CareerProfileVersionFile parsed,
        IReadOnlySet<string> skillKeys,
        List<ContentViolation> violations)
    {
        var relativeParts = file.Split('/', '\\');
        var directoryName = relativeParts.Length > 1 ? relativeParts[^2] : string.Empty;
        var nameMatch = VersionFileName.Match(relativeParts[^1]);
        var prefix = parsed.ProfileKey.Split('-')[0] + ".";

        // Rule 2: profile key and version agree with the file's location.
        if (parsed.ProfileKey.Length > MaxProfileKeyLength || !KebabCase.IsMatch(parsed.ProfileKey))
        {
            Add(violations, file, "$.profileKey", $"Profile key '{parsed.ProfileKey}' must be lowercase kebab-case, at most {MaxProfileKeyLength} characters.");
        }

        if (!string.Equals(parsed.ProfileKey, directoryName, StringComparison.Ordinal))
        {
            Add(violations, file, "$.profileKey", $"Profile key '{parsed.ProfileKey}' must equal the directory name '{directoryName}'.");
        }

        if (!nameMatch.Success)
        {
            Add(violations, file, "$.version", "The file name must be v<N>.json where N is the version number.");
        }
        else
        {
            var versionFromName = int.Parse(nameMatch.Groups[1].Value, CultureInfo.InvariantCulture);
            if (parsed.Version < 1 || parsed.Version != versionFromName)
            {
                Add(violations, file, "$.version", $"Version {parsed.Version} must equal the version in the file name ({versionFromName}).");
            }
        }

        ValidateCompetencies(file, parsed, prefix, skillKeys, violations);
        ValidateQuestionTypeMix(file, parsed, violations);
        ValidateRubric(file, parsed, violations);

        // Rule 11: profile display name length and non-emptiness.
        if (string.IsNullOrWhiteSpace(parsed.DisplayName) || parsed.DisplayName.Length > MaxDisplayNameLength)
        {
            Add(violations, file, "$.displayName", $"Display name must be non-empty and at most {MaxDisplayNameLength} characters.");
        }

        if (string.IsNullOrWhiteSpace(parsed.Description))
        {
            Add(violations, file, "$.description", "Description must not be empty.");
        }

        if (parsed.ChangeNotes is not null && string.IsNullOrWhiteSpace(parsed.ChangeNotes))
        {
            Add(violations, file, "$.changeNotes", "Change notes must not be blank when present.");
        }

        for (var index = 0; index < parsed.CodingCapabilities.Count; index++)
        {
            var capability = parsed.CodingCapabilities[index];
            var path = $"$.codingCapabilities[{index}]";

            if (capability.Language is not ("csharp" or "python"))
            {
                Add(violations, file, $"{path}.language", "Only the csharp and python languages are allowed.");
            }

            if (capability.EditorMode != "static-review")
            {
                Add(violations, file, $"{path}.editorMode", "Only static-review is allowed.");
            }

            if (!capability.StaticReview)
            {
                Add(violations, file, $"{path}.staticReview", "Static review must be enabled.");
            }

            if (capability.Execution)
            {
                Add(violations, file, $"{path}.execution", "Code execution is not allowed.");
            }
        }
    }

    private static void ValidateCompetencies(
        string file,
        CareerProfileVersionFile parsed,
        string prefix,
        IReadOnlySet<string> skillKeys,
        List<ContentViolation> violations)
    {
        var competencyKeys = new HashSet<string>(StringComparer.Ordinal);
        var totalWeight = 0m;

        for (var index = 0; index < parsed.Competencies.Count; index++)
        {
            var competency = parsed.Competencies[index];
            var path = $"$.competencies[{index}]";

            // Rule 3: key uniqueness, prefix, charset and length (each checked independently).
            if (!competency.Key.StartsWith(prefix, StringComparison.Ordinal))
            {
                Add(violations, file, $"{path}.key", $"Competency key '{competency.Key}' must start with '{prefix}'.");
            }

            if (competency.Key.Length > MaxCompetencyKeyLength || !CompetencyKey.IsMatch(competency.Key))
            {
                Add(violations, file, $"{path}.key", $"Competency key '{competency.Key}' must be lowercase with '.' and '-' only, at most {MaxCompetencyKeyLength} characters.");
            }

            if (!competencyKeys.Add(competency.Key))
            {
                Add(violations, file, $"{path}.key", $"Competency key '{competency.Key}' is used more than once.");
            }

            // Rule 4: coverage weight range; the sum is checked after the loop.
            if (competency.CoverageWeight <= 0m || competency.CoverageWeight > 1m)
            {
                Add(violations, file, $"{path}.coverageWeight", "Coverage weight must be greater than 0 and at most 1.");
            }

            totalWeight += competency.CoverageWeight;

            // Rule 10: stored as numeric(6,5).
            if (competency.CoverageWeight.Scale > 5)
            {
                Add(violations, file, $"{path}.coverageWeight", "Coverage weight must have at most 5 decimal places.");
            }

            // Rule 11: key text lengths.
            if (string.IsNullOrWhiteSpace(competency.DisplayName) || competency.DisplayName.Length > MaxDisplayNameLength)
            {
                Add(violations, file, $"{path}.displayName", $"Display name must be non-empty and at most {MaxDisplayNameLength} characters.");
            }

            if (string.IsNullOrWhiteSpace(competency.Category) || competency.Category.Length > MaxCategoryLength)
            {
                Add(violations, file, $"{path}.category", $"Category must be non-empty and at most {MaxCategoryLength} characters.");
            }

            if (string.IsNullOrWhiteSpace(competency.Description))
            {
                Add(violations, file, $"{path}.description", "Description must not be empty.");
            }

            // Rule 5: level expectations, skills and scenario seeds.
            foreach (var level in Levels)
            {
                if (!competency.LevelExpectations.TryGetValue(level, out var expectation) || string.IsNullOrWhiteSpace(expectation))
                {
                    Add(violations, file, $"{path}.levelExpectations.{level}", $"Level expectation for '{level}' must not be empty.");
                }
            }

            if (competency.Skills.Count == 0)
            {
                Add(violations, file, $"{path}.skills", "A competency must reference at least one skill.");
            }

            var skillKeysInCompetency = new HashSet<string>(StringComparer.Ordinal);
            for (var skillIndex = 0; skillIndex < competency.Skills.Count; skillIndex++)
            {
                var skill = competency.Skills[skillIndex];
                var skillPath = $"{path}.skills[{skillIndex}]";

                if (!skillKeysInCompetency.Add(skill.Key))
                {
                    Add(violations, file, $"{skillPath}.key", $"Skill '{skill.Key}' is referenced more than once in this competency.");
                }

                // Rule 6: the skill exists in the catalogue.
                if (!skillKeys.Contains(skill.Key))
                {
                    Add(violations, file, $"{skillPath}.key", $"Skill '{skill.Key}' does not exist in skills.json.");
                }

                if (skill.Relevance <= 0m || skill.Relevance > 1m)
                {
                    Add(violations, file, $"{skillPath}.relevance", "Relevance must be greater than 0 and at most 1.");
                }

                if (skill.Relevance.Scale > 5)
                {
                    Add(violations, file, $"{skillPath}.relevance", "Relevance must have at most 5 decimal places.");
                }
            }

            if (competency.ScenarioSeeds.Count == 0)
            {
                Add(violations, file, $"{path}.scenarioSeeds", "A competency must have at least one scenario seed.");
            }

            for (var seedIndex = 0; seedIndex < competency.ScenarioSeeds.Count; seedIndex++)
            {
                if (string.IsNullOrWhiteSpace(competency.ScenarioSeeds[seedIndex]))
                {
                    Add(violations, file, $"{path}.scenarioSeeds[{seedIndex}]", "Scenario seed must not be empty.");
                }
            }
        }

        if (Math.Abs(totalWeight - 1m) > SumTolerance)
        {
            Add(violations, file, "$.competencies", $"Coverage weights sum to {totalWeight} instead of 1.");
        }
    }

    private static void ValidateQuestionTypeMix(string file, CareerProfileVersionFile parsed, List<ContentViolation> violations)
    {
        foreach (var level in Levels)
        {
            if (!parsed.QuestionTypeMix.TryGetValue(level, out var shares))
            {
                Add(violations, file, $"$.questionTypeMix.{level}", $"Question type mix for '{level}' is missing.");
                continue;
            }

            var path = $"$.questionTypeMix.{level}";
            var total = 0m;

            foreach (var questionType in QuestionTypes)
            {
                if (!shares.TryGetValue(questionType, out var share))
                {
                    Add(violations, file, $"{path}.{questionType}", $"Question type '{questionType}' is missing.");
                    continue;
                }

                if (share < 0m || share > 1m)
                {
                    Add(violations, file, $"{path}.{questionType}", "Share must be between 0 and 1.");
                }

                if (share.Scale > 5)
                {
                    Add(violations, file, $"{path}.{questionType}", "Share must have at most 5 decimal places.");
                }

                total += share;
            }

            foreach (var optionalType in OptionalQuestionTypes)
            {
                if (!shares.TryGetValue(optionalType, out var optionalShare))
                {
                    continue;
                }

                if (optionalShare < 0m || optionalShare >= 1m)
                {
                    Add(violations, file, $"{path}.{optionalType}", "Share must be at least 0 and less than 1.");
                }

                if (optionalShare.Scale > 5)
                {
                    Add(violations, file, $"{path}.{optionalType}", "Share must have at most 5 decimal places.");
                }

                total += optionalShare;
            }

            if (shares.TryGetValue(CodeWritingQuestionType, out var codeWritingShare))
            {
                if (!HasStaticReviewCapability(parsed.CodingCapabilities))
                {
                    Add(violations, file, $"{path}.{CodeWritingQuestionType}", "Question type 'codeWriting' requires a csharp or python static-review capability.");
                }

                if (codeWritingShare < 0m || codeWritingShare >= 1m)
                {
                    Add(violations, file, $"{path}.{CodeWritingQuestionType}", "Share must be at least 0 and less than 1.");
                }

                if (codeWritingShare.Scale > 5)
                {
                    Add(violations, file, $"{path}.{CodeWritingQuestionType}", "Share must have at most 5 decimal places.");
                }

                total += codeWritingShare;
            }

            if (shares.TryGetValue(BehavioralQuestionType, out var behavioralShare))
            {
                if (behavioralShare < 0m || behavioralShare >= 1m)
                {
                    Add(violations, file, $"{path}.{BehavioralQuestionType}", "Share must be at least 0 and less than 1.");
                }

                if (behavioralShare.Scale > 5)
                {
                    Add(violations, file, $"{path}.{BehavioralQuestionType}", "Share must have at most 5 decimal places.");
                }

                total += behavioralShare;
            }

            if (Math.Abs(total - 1m) > SumTolerance)
            {
                Add(violations, file, path, $"Question type shares for '{level}' sum to {total} instead of 1.");
            }
        }
    }

    private static bool HasStaticReviewCapability(IReadOnlyList<CodingCapability> capabilities) =>
        capabilities.Any(capability =>
            capability.Language is "csharp" or "python"
            && capability.EditorMode == "static-review"
            && capability.StaticReview
            && !capability.Execution);

    private static void ValidateRubric(string file, CareerProfileVersionFile parsed, List<ContentViolation> violations)
    {
        // Rule 9: rubric version label.
        if (string.IsNullOrWhiteSpace(parsed.Rubric.RubricVersion) || parsed.Rubric.RubricVersion.Length > MaxRubricVersionLength)
        {
            Add(violations, file, "$.rubric.rubricVersion", $"Rubric version must be non-empty and at most {MaxRubricVersionLength} characters.");
        }

        var dimensionKeys = new HashSet<string>(StringComparer.Ordinal);
        var totalWeight = 0m;

        for (var index = 0; index < parsed.Rubric.Dimensions.Count; index++)
        {
            var dimension = parsed.Rubric.Dimensions[index];
            var path = $"$.rubric.dimensions[{index}]";

            if (string.IsNullOrWhiteSpace(dimension.Key))
            {
                Add(violations, file, $"{path}.key", "Rubric dimension key must not be empty.");
            }

            if (!dimensionKeys.Add(dimension.Key))
            {
                Add(violations, file, $"{path}.key", $"Rubric dimension key '{dimension.Key}' is used more than once.");
            }

            if (dimension.Weight <= 0m || dimension.Weight > 1m)
            {
                Add(violations, file, $"{path}.weight", "Weight must be greater than 0 and at most 1.");
            }

            if (dimension.Weight.Scale > 5)
            {
                Add(violations, file, $"{path}.weight", "Weight must have at most 5 decimal places.");
            }

            totalWeight += dimension.Weight;

            if (string.IsNullOrWhiteSpace(dimension.DisplayName) || dimension.DisplayName.Length > MaxDisplayNameLength)
            {
                Add(violations, file, $"{path}.displayName", $"Display name must be non-empty and at most {MaxDisplayNameLength} characters.");
            }

            if (string.IsNullOrWhiteSpace(dimension.EvidenceRequirement))
            {
                Add(violations, file, $"{path}.evidenceRequirement", "Evidence requirement must not be empty.");
            }

            foreach (var band in AnchorBands)
            {
                if (!dimension.Anchors.TryGetValue(band, out var anchor) || string.IsNullOrWhiteSpace(anchor))
                {
                    Add(violations, file, $"{path}.anchors", $"Anchor band '{band}' must not be empty.");
                }
            }
        }

        if (Math.Abs(totalWeight - 1m) > SumTolerance)
        {
            Add(violations, file, "$.rubric.dimensions", $"Rubric weights sum to {totalWeight} instead of 1.");
        }
    }

    private static bool TryParse(string json, string file, List<ContentViolation> violations, out JsonNode node)
    {
        try
        {
            node = JsonNode.Parse(json) ?? throw new JsonException("The file is empty.");
            return true;
        }
        catch (JsonException exception)
        {
            violations.Add(new ContentViolation(file, "$", $"Invalid JSON: {exception.Message}"));
            node = null!;
            return false;
        }
    }

    private static IEnumerable<ContentViolation> SchemaErrors(string file, JsonSchema schema, JsonNode node)
    {
        var results = schema.Evaluate(
            JsonSerializer.SerializeToElement(node),
            new EvaluationOptions { OutputFormat = OutputFormat.List });

        if (results.IsValid)
        {
            return [];
        }

        var violations = new List<ContentViolation>();
        foreach (var detail in results.Details ?? [])
        {
            if (detail.IsValid || detail.Errors is not { Count: > 0 })
            {
                continue;
            }

            // Container messages ("these properties failed") duplicate the leaf errors below them.
            if (detail.Errors.ContainsKey("properties") || detail.Errors.ContainsKey("additionalProperties"))
            {
                continue;
            }

            var path = ToJsonPath(detail.InstanceLocation.ToString());
            violations.AddRange(detail.Errors.Values.Select(message => new ContentViolation(file, path, message)));
        }

        return violations;
    }

    private static string ToJsonPath(string pointer)
    {
        if (string.IsNullOrEmpty(pointer))
        {
            return "$";
        }

        var builder = new StringBuilder("$");
        foreach (var rawSegment in pointer.Split('/').Skip(1))
        {
            var segment = rawSegment.Replace("~1", "/").Replace("~0", "~");
            if (int.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out var index))
            {
                builder.Append('[').Append(index).Append(']');
            }
            else
            {
                builder.Append('.').Append(segment);
            }
        }

        return builder.ToString();
    }

    private static JsonSchema LoadSchema(string fileName)
    {
        var assembly = typeof(CareerProfileValidator).Assembly;
        var resourceName = $"{typeof(CareerProfileValidator).Namespace}.{fileName}";

        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded schema '{resourceName}' was not found.");

        using var reader = new StreamReader(stream);
        return JsonSchema.FromText(reader.ReadToEnd());
    }

    private static void Add(List<ContentViolation> violations, string file, string path, string message) =>
        violations.Add(new ContentViolation(file, path, message));
}
