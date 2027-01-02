using System.Text.Json;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.DesignProblems;
using InterviewCoach.UnitTests.CareerProfiles;
using Json.Schema;

namespace InterviewCoach.UnitTests.DesignProblems;

public sealed class DesignProblemContentTests
{
    private static readonly string[] Profiles = ["dotnet-backend-engineer", "ai-engineer"];
    private static readonly string[] Levels = ["mid", "senior", "architect"];

    private static readonly string RepoRoot =
        Path.GetFullPath(Path.Combine(RepoPaths.CareerProfileContent, "..", ".."));

    [Theory]
    [InlineData("dotnet-backend-engineer")]
    [InlineData("ai-engineer")]
    public void A_problem_file_holds_four_valid_released_problems(string profileKey)
    {
        var schema = JsonSchema.FromText(File.ReadAllText(Path.Combine(
            RepoRoot, "src", "InterviewCoach.Infrastructure", "DesignProblems", "DesignProblems.schema.json")));
        using var document = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(RepoRoot, "content", "design-problems", $"{profileKey}.json")));
        var result = schema.Evaluate(document.RootElement, new EvaluationOptions { OutputFormat = OutputFormat.List });
        Assert.True(result.IsValid, JsonSerializer.Serialize(result));

        var problems = DesignProblemCatalog.For(profileKey);
        Assert.Equal(4, problems.Count);
        Assert.All(problems, problem => Assert.Equal("released", problem.ReviewStatus));
        foreach (var level in Levels)
        {
            Assert.True(problems.Count(problem => problem.Levels.Contains(level)) >= 2, level);
        }

        var published = CareerProfileContentLoader.Load(RepoPaths.CareerProfileContent).Files
            .Where(file => file.Content.ProfileKey == profileKey)
            .OrderBy(file => file.Content.Version)
            .Last().Content.Competencies.Select(competency => competency.Key).ToHashSet(StringComparer.Ordinal);

        foreach (var problem in problems)
        {
            Assert.Contains(problem.LeadCompetencyKey, published);
            Assert.NotEmpty(problem.SupportCompetencyKeys);
            Assert.All(problem.SupportCompetencyKeys, key => Assert.Contains(key, published));
            string[] own = [problem.LeadCompetencyKey, .. problem.SupportCompetencyKeys];
            Assert.Equal(own.Length, own.Distinct().Count());
            foreach (var level in problem.Levels)
            {
                var count = problem.Checklist.Count(item => item.Levels.Contains(level));
                Assert.True(count is >= 6 and <= 10, $"{problem.Id} {level}: {count} items");
            }

            Assert.Equal(problem.Checklist.Count, problem.Checklist.Select(item => item.Id).Distinct().Count());
            Assert.All(problem.Checklist, item =>
            {
                Assert.False(string.IsNullOrWhiteSpace(item.Text));
                Assert.Contains(item.Stage, DesignStages.All);
                Assert.All(item.Levels, level => Assert.Contains(level, problem.Levels));
                Assert.Contains(item.CompetencyKey, own);
            });
            Assert.NotEmpty(problem.Sources);
            Assert.All(problem.Sources, source => Assert.Equal(
                Uri.UriSchemeHttps, new Uri(source.Url, UriKind.Absolute).Scheme));
        }
    }

    [Fact]
    public void Problem_ids_are_unique_and_a_problem_is_found_by_id_in_any_review_status()
    {
        var all = Profiles.SelectMany(DesignProblemCatalog.For).ToList();

        Assert.Equal(8, all.Select(problem => problem.Id).Distinct().Count());
        Assert.Same(all[0], DesignProblemCatalog.Find(all[0].Id));
        Assert.Null(DesignProblemCatalog.Find("missing"));
        Assert.Null(DesignProblemCatalog.Find(null));
        Assert.Empty(DesignProblemCatalog.For("missing-profile"));
    }

    [Fact]
    public void The_deploy_file_never_turns_draft_problems_on()
    {
        var deployed = JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(RepoRoot, "deploy", "cloudrun.env.json")))!;

        Assert.DoesNotContain(deployed.Keys, key => key.Contains("DraftDesignProblems", StringComparison.OrdinalIgnoreCase));
    }
}
