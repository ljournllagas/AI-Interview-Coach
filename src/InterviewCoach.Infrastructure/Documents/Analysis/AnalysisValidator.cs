using System.Text.Json;
using InterviewCoach.Domain.Documents;
using Json.Schema;

namespace InterviewCoach.Infrastructure.Documents.Analysis;

public sealed record AnalysisValidationResult(string? Json, string? ErrorPath, string? ErrorMessage)
{
    public bool IsValid => ErrorPath is null;
}

public static class AnalysisValidator
{
    private const string InvalidValue = "This value isn't valid.";
    private const string UnknownSkill = "Choose a skill from the catalogue.";

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private static readonly JsonSchema JobDescriptionSchema =
        JsonSchema.FromText(AnalysisSchemas.StrictSchema(DocumentKinds.JobDescription));

    private static readonly JsonSchema ResumeSchema =
        JsonSchema.FromText(AnalysisSchemas.StrictSchema(DocumentKinds.Resume));

    public static AnalysisValidationResult Validate(string kind, JsonElement analysis, IReadOnlySet<string> catalogueKeys)
    {
        var results = Schema(kind).Evaluate(analysis, new EvaluationOptions { OutputFormat = OutputFormat.List });

        if (!results.IsValid)
        {
            var detail = results.Details?.FirstOrDefault(evaluated =>
                !evaluated.IsValid
                && evaluated.Errors is { Count: > 0 }
                && !evaluated.Errors.ContainsKey("properties")
                && !evaluated.Errors.ContainsKey("additionalProperties"));

            // A missing required property fails at its parent, which is the document root for top-level fields.
            var pointer = detail?.InstanceLocation.ToString();
            return new AnalysisValidationResult(
                null,
                string.IsNullOrEmpty(pointer) ? "/" : pointer,
                InvalidValue);
        }

        if (kind == DocumentKinds.JobDescription)
        {
            var jobDescription = JsonSerializer.Deserialize<JobDescriptionAnalysis>(analysis, SerializerOptions)!;
            var error = FirstUnknownSkill(jobDescription.RequiredSkills, "/requiredSkills", catalogueKeys)
                ?? FirstUnknownSkill(jobDescription.NiceToHaveSkills, "/niceToHaveSkills", catalogueKeys);

            return error ?? new AnalysisValidationResult(
                JsonSerializer.Serialize(jobDescription, SerializerOptions),
                null,
                null);
        }

        var resume = JsonSerializer.Deserialize<ResumeAnalysis>(analysis, SerializerOptions)!;
        return FirstUnknownSkill(resume.Skills, "/skills", catalogueKeys)
            ?? new AnalysisValidationResult(JsonSerializer.Serialize(resume, SerializerOptions), null, null);
    }

    private static JsonSchema Schema(string kind) => kind switch
    {
        DocumentKinds.JobDescription => JobDescriptionSchema,
        DocumentKinds.Resume => ResumeSchema,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown document kind."),
    };

    private static AnalysisValidationResult? FirstUnknownSkill(
        IReadOnlyList<Skill> skills,
        string path,
        IReadOnlySet<string> catalogueKeys)
    {
        for (var index = 0; index < skills.Count; index++)
        {
            if (skills[index].SkillKey is { } key && !catalogueKeys.Contains(key))
            {
                return new AnalysisValidationResult(null, $"{path}/{index}/skillKey", UnknownSkill);
            }
        }

        return null;
    }
}
