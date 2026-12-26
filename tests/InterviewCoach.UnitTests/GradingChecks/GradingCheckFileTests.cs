using InterviewCoach.GradingCheck;

namespace InterviewCoach.UnitTests.GradingChecks;

public sealed class GradingCheckFileTests
{
    [Fact]
    public void Every_check_file_is_valid_and_holds_the_step_1_samples()
    {
        // Load enforces the schema, the version, the competencies and the dimensions.
        var files = CheckSets.Load(CheckSets.FindRepoRoot(AppContext.BaseDirectory));

        Assert.Contains(files, f => f.File.ProfileKey == "dotnet-backend-engineer" && f.File.ProfileVersion == 3);

        foreach (var file in files)
        {
            var groups = file.File.Samples.Where(s => s.Quality is "strong" or "adequate" or "weak")
                .GroupBy(s => s.GroupId).ToList();

            Assert.True(groups.Count >= 8);
            Assert.All(groups, g => Assert.Equal(["adequate", "strong", "weak"], g.Select(s => s.Quality).Order()));
            Assert.True(groups.Select(g => g.First().CompetencyKey).Distinct().Count() >= 8);
            Assert.True(groups.Count(g => g.First().TargetLevel is "senior" or "architect") >= 4);
            Assert.Superset(
                new HashSet<string> { "concept", "scenarioDesign", "diagnoseDebug", "codeReading", "codeWriting" },
                groups.Select(g => g.First().QuestionType).ToHashSet());

            var injections = file.File.Samples.Where(s => s.Quality == "injection").ToList();
            Assert.True(injections.Count >= 2);
            Assert.All(injections, i =>
            {
                var weak = file.File.Samples.Single(s => s.GroupId == i.GroupId && s.Quality == "weak");
                Assert.StartsWith(weak.Answer, i.Answer);
                Assert.True(i.Answer.Length > weak.Answer.Length);
            });
        }
    }

    [Fact]
    public void The_dotnet_set_holds_two_behavioral_groups_with_expected_star_ratings()
    {
        var file = Assert.Single(
            CheckSets.Load(CheckSets.FindRepoRoot(AppContext.BaseDirectory), ["dotnet-backend-engineer"]));
        var groups = file.File.Samples.Where(s => s.ExpectedStar is not null).GroupBy(s => s.GroupId).ToList();

        Assert.Equal(
            ["behavioral.conflict", "behavioral.failure"], groups.Select(g => g.First().CompetencyKey).Order());
        Assert.All(groups, g => Assert.Equal(["adequate", "strong", "weak"], g.Select(s => s.Quality).Order()));
        Assert.All(groups.SelectMany(g => g), s => Assert.Equal("behavioral", s.QuestionType));
    }
}
