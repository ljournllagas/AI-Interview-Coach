using System.Text.Json;
using System.Text.Json.Nodes;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Infrastructure.Documents.Analysis;

namespace InterviewCoach.UnitTests.Documents;

public sealed class AnalysisValidatorTests
{
    private static readonly IReadOnlySet<string> Catalogue = new HashSet<string> { "efcore" };

    [Fact]
    public void Valid_analysis_returns_canonical_json()
    {
        var result = AnalysisValidator.Validate(DocumentKinds.JobDescription, Element(ValidJobDescription), Catalogue);

        Assert.True(result.IsValid, result.ErrorMessage);
        Assert.Null(result.ErrorPath);
        Assert.NotNull(result.Json);

        var canonical = JsonNode.Parse(result.Json)!;
        Assert.Equal("Senior .NET Engineer", canonical["title"]!.GetValue<string>());
        Assert.Equal("senior", canonical["seniority"]!.GetValue<string>());
        Assert.Contains("\"title\"", result.Json);
        Assert.DoesNotContain("\"Title\"", result.Json);
    }

    [Fact]
    public void Over_limit_string_names_its_path()
    {
        var json = ValidJobDescription.Replace(
            "\"title\": \"Senior .NET Engineer\"",
            $"\"title\": \"{new string('x', 201)}\"",
            StringComparison.Ordinal);

        var result = AnalysisValidator.Validate(DocumentKinds.JobDescription, Element(json), Catalogue);

        Assert.False(result.IsValid);
        Assert.Equal("/title", result.ErrorPath);
        Assert.Equal("This value isn't valid.", result.ErrorMessage);
        Assert.Null(result.Json);
    }

    [Fact]
    public void Missing_field_names_root()
    {
        var json = ValidJobDescription.Replace("\"summary\": \"Builds APIs.\",", string.Empty, StringComparison.Ordinal);

        var result = AnalysisValidator.Validate(DocumentKinds.JobDescription, Element(json), Catalogue);

        Assert.False(result.IsValid);
        Assert.Equal("/", result.ErrorPath);
    }

    [Fact]
    public void Unknown_skill_key_is_rejected()
    {
        var json = ValidJobDescription.Replace(
            "{\"name\": \"ASP.NET Core\", \"skillKey\": null}",
            "{\"name\": \"Invented\", \"skillKey\": \"nope\"}",
            StringComparison.Ordinal);

        var result = AnalysisValidator.Validate(DocumentKinds.JobDescription, Element(json), Catalogue);

        Assert.False(result.IsValid);
        Assert.Equal("/requiredSkills/0/skillKey", result.ErrorPath);
        Assert.Equal("Choose a skill from the catalogue.", result.ErrorMessage);
    }

    [Fact]
    public void Bad_enum_is_rejected()
    {
        var json = ValidJobDescription.Replace("\"seniority\": \"senior\"", "\"seniority\": \"superunknown\"", StringComparison.Ordinal);

        var result = AnalysisValidator.Validate(DocumentKinds.JobDescription, Element(json), Catalogue);

        Assert.False(result.IsValid);
        Assert.Equal("/seniority", result.ErrorPath);
    }

    private const string ValidJobDescription = """
        {
          "title": "Senior .NET Engineer",
          "company": null,
          "summary": "Builds APIs.",
          "seniority": "senior",
          "requiredSkills": [{"name": "ASP.NET Core", "skillKey": null}],
          "niceToHaveSkills": [],
          "responsibilities": ["Design services."]
        }
        """;

    private static JsonElement Element(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
