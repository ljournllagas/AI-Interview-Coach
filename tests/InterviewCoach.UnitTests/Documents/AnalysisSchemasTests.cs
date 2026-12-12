using System.Text.Json.Nodes;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Infrastructure.Documents.Analysis;

namespace InterviewCoach.UnitTests.Documents;

public sealed class AnalysisSchemasTests
{
    private static readonly string[] GeminiBanned =
        ["maxLength", "maxItems", "minimum", "maximum", "pattern", "additionalProperties"];

    [Fact]
    public void Strict_schema_has_limits_and_gemini_schema_has_none()
    {
        var strict = JsonNode.Parse(AnalysisSchemas.StrictSchema(DocumentKinds.JobDescription))!;
        var properties = strict["properties"]!.AsObject();

        Assert.Equal(200, properties["title"]!["maxLength"]!.GetValue<int>());
        Assert.Equal(30, properties["requiredSkills"]!["maxItems"]!.GetValue<int>());
        Assert.False(strict["additionalProperties"]!.GetValue<bool>());

        foreach (var kind in new[] { DocumentKinds.JobDescription, DocumentKinds.Resume })
        {
            var gemini = JsonNode.Parse(AnalysisSchemas.GeminiSchema(kind))!;

            foreach (var keyword in GeminiBanned)
            {
                Assert.DoesNotContain($"\"{keyword}\"", AnalysisSchemas.GeminiSchema(kind));
            }

            AssertEveryPropertyIsRequired(gemini);
        }

        var seniority = JsonNode.Parse(AnalysisSchemas.GeminiSchema(DocumentKinds.JobDescription))!;
        Assert.Equal(
            ["junior", "mid", "senior", "architect", "unknown"],
            seniority["properties"]!["seniority"]!["enum"]!.AsArray().Select(value => value!.GetValue<string>()));
    }

    private static void AssertEveryPropertyIsRequired(JsonNode node)
    {
        switch (node)
        {
            case JsonObject obj:
                if (obj["properties"] is JsonObject properties)
                {
                    var required = obj["required"]!.AsArray().Select(value => value!.GetValue<string>()).ToHashSet();
                    Assert.Equal(properties.Select(property => property.Key).ToHashSet(), required);
                }

                foreach (var value in obj.Select(property => property.Value).ToList())
                {
                    AssertEveryPropertyIsRequired(value!);
                }

                break;

            case JsonArray array:
                foreach (var item in array.ToList())
                {
                    AssertEveryPropertyIsRequired(item!);
                }

                break;
        }
    }
}
