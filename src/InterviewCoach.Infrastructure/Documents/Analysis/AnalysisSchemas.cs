using System.Text.Json.Nodes;
using InterviewCoach.Domain.Documents;

namespace InterviewCoach.Infrastructure.Documents.Analysis;

public static class AnalysisSchemas
{
    private static readonly string[] GeminiUnsupported =
        ["maxLength", "maxItems", "minimum", "maximum", "pattern", "additionalProperties"];

    public static string StrictSchema(string kind) => kind switch
    {
        DocumentKinds.JobDescription => LoadSchema("job-description-analysis.schema.json"),
        DocumentKinds.Resume => LoadSchema("resume-analysis.schema.json"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown document kind."),
    };

    public static string GeminiSchema(string kind) => StripKeywords(JsonNode.Parse(StrictSchema(kind))!).ToJsonString();

    private static JsonNode StripKeywords(JsonNode node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var keyword in GeminiUnsupported)
                {
                    obj.Remove(keyword);
                }

                foreach (var (_, value) in obj.ToList())
                {
                    StripKeywords(value!);
                }

                break;

            case JsonArray array:
                foreach (var item in array.ToList())
                {
                    StripKeywords(item!);
                }

                break;
        }

        return node;
    }

    private static string LoadSchema(string fileName)
    {
        var assembly = typeof(AnalysisSchemas).Assembly;
        var resourceName = $"{typeof(AnalysisSchemas).Namespace}.{fileName}";

        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded schema '{resourceName}' was not found.");

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
