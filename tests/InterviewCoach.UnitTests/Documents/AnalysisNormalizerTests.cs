using System.Text;
using InterviewCoach.Infrastructure.Documents.Analysis;

namespace InterviewCoach.UnitTests.Documents;

public sealed class AnalysisNormalizerTests
{
    private static readonly IReadOnlySet<string> Catalogue = new HashSet<string> { "efcore" };

    [Fact]
    public void Truncates_strings_and_lists()
    {
        var jobDescription = new JobDescriptionAnalysis(
            new string('t', 250),
            null,
            new string('s', 600),
            "mid",
            [],
            [],
            Enumerable.Range(0, 35).Select(index => $"responsibility {index}").ToList());

        var normalizedJobDescription = AnalysisNormalizer.Normalize(jobDescription, Catalogue);

        Assert.Equal(200, normalizedJobDescription.Title.Length);
        Assert.Equal(500, normalizedJobDescription.Summary.Length);
        Assert.Equal(30, normalizedJobDescription.Responsibilities.Count);
        Assert.Equal("responsibility 0", normalizedJobDescription.Responsibilities[0]);
        Assert.Equal("responsibility 29", normalizedJobDescription.Responsibilities[^1]);

        var resume = new ResumeAnalysis(
            new string('s', 600),
            "unknown",
            7.5m,
            [],
            Enumerable.Range(0, 25)
                .Select(index => new ResumeRole(
                    "Title",
                    "Company",
                    null,
                    null,
                    Enumerable.Range(0, 7).Select(highlight => $"highlight {highlight}").ToList()))
                .ToList());

        var normalizedResume = AnalysisNormalizer.Normalize(resume, Catalogue);

        Assert.Equal(500, normalizedResume.Summary.Length);
        Assert.Equal(20, normalizedResume.Roles.Count);
        Assert.Equal(5, normalizedResume.Roles[0].Highlights.Count);
        Assert.Equal("highlight 0", normalizedResume.Roles[0].Highlights[0]);
        Assert.Equal("highlight 4", normalizedResume.Roles[0].Highlights[^1]);
    }

    [Fact]
    public void Truncation_does_not_split_a_surrogate_pair()
    {
        var summary = new string('a', 499) + "😀" + "b";

        var normalized = AnalysisNormalizer.Normalize(JobDescription(summary), Catalogue);

        Assert.Equal(499, normalized.Summary.Length);

        // Throws on a lone surrogate, which is what a split pair would leave behind.
        Assert.Equal(499, new UTF8Encoding(false, true).GetBytes(normalized.Summary).Length);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-0.5)]
    [InlineData(61)]
    public void Out_of_range_years_become_null(double years)
    {
        var normalized = AnalysisNormalizer.Normalize(Resume((decimal)years), Catalogue);

        Assert.Null(normalized.YearsOfExperience);
    }

    [Fact]
    public void Years_in_range_stay()
    {
        var normalized = AnalysisNormalizer.Normalize(Resume(7.5m), Catalogue);

        Assert.Equal(7.5m, normalized.YearsOfExperience);
    }

    [Theory]
    [InlineData("2024-13", null)]
    [InlineData("Jan 2024", null)]
    [InlineData("24", null)]
    [InlineData("2024", "2024")]
    [InlineData("2024-01", "2024-01")]
    public void Malformed_dates_become_null(string value, string? expected)
    {
        var resume = new ResumeAnalysis(
            "Summary",
            "senior",
            10m,
            [],
            [new ResumeRole("Title", "Company", value, value, [])]);

        var normalized = AnalysisNormalizer.Normalize(resume, Catalogue);

        Assert.Equal(expected, normalized.Roles[0].StartDate);
        Assert.Equal(expected, normalized.Roles[0].EndDate);
    }

    [Fact]
    public void Unknown_skill_keys_become_null()
    {
        var jobDescription = JobDescription("Summary") with
        {
            RequiredSkills = [new Skill("Entity Framework Core", "efcore"), new Skill("Invented", "nope")],
        };

        var normalized = AnalysisNormalizer.Normalize(jobDescription, Catalogue);

        Assert.Equal("efcore", normalized.RequiredSkills[0].SkillKey);
        Assert.Null(normalized.RequiredSkills[1].SkillKey);
        Assert.Equal("Invented", normalized.RequiredSkills[1].Name);
    }

    private static JobDescriptionAnalysis JobDescription(string summary) =>
        new("Title", null, summary, "senior", [], [], []);

    private static ResumeAnalysis Resume(decimal years) =>
        new("Summary", "senior", years, [], []);
}
