using System.Text.Json;
using InterviewCoach.Application.Interviews;
using InterviewCoach.GradingCheck;

namespace InterviewCoach.UnitTests.Interviews;

public sealed class ScoreCheckRulesTests
{
    private static readonly Dictionary<string, decimal> Equal = new() { ["a"] = 0.5m, ["b"] = 0.5m };

    private static EvaluationDimension Scored(string key, int score) => new(key, key, score, true, "e");

    private static EvaluationDimension NotAssessed(string key) => new(key, key, null, false, "e");

    private static (decimal?, decimal?, string) Compare(
        EvaluationDimension[] first, EvaluationDimension[] second, Dictionary<string, decimal>? weights = null) =>
        ScoreCheckRules.Compare(first, second, weights ?? Equal);

    [Fact]
    public void Close_scores_agree()
    {
        Assert.Equal(
            (7.00m, 7.50m, ScoreCheckRules.Agree),
            Compare([Scored("a", 7), Scored("b", 7)], [Scored("a", 7), Scored("b", 8)]));
    }

    [Fact]
    public void An_overall_difference_equal_to_the_tolerance_differs()
    {
        Assert.Equal(
            (7.00m, 8.00m, ScoreCheckRules.Differ),
            Compare([Scored("a", 7), Scored("b", 7)], [Scored("a", 8), Scored("b", 8)]));
    }

    [Fact]
    public void A_dimension_two_points_apart_differs_even_when_the_overall_matches()
    {
        Assert.Equal(
            (8.00m, 8.00m, ScoreCheckRules.Differ),
            Compare([Scored("a", 7), Scored("b", 9)], [Scored("a", 9), Scored("b", 7)]));
    }

    [Fact]
    public void Only_dimensions_assessed_in_both_checks_count()
    {
        Assert.Equal(
            (6.00m, 6.00m, ScoreCheckRules.Agree),
            Compare([Scored("a", 2), Scored("b", 6)], [NotAssessed("a"), Scored("b", 6)]));
    }

    [Fact]
    public void No_common_dimension_cannot_be_compared()
    {
        Assert.Equal(
            ((decimal?)null, (decimal?)null, ScoreCheckRules.NotComparable),
            Compare([Scored("a", 7), NotAssessed("b")], [NotAssessed("a"), Scored("b", 7)]));
    }

    [Fact]
    public void The_overall_is_weighted_and_rounded_to_two_places()
    {
        var (first, _, _) = ScoreCheckRules.Compare(
            [Scored("a", 5), Scored("b", 6)],
            [Scored("a", 5), Scored("b", 6)],
            new Dictionary<string, decimal> { ["a"] = 1m, ["b"] = 2m });

        Assert.Equal(5.67m, first);
    }

    [Fact]
    public void Tolerance_matches_the_committed_baseline()
    {
        var root = CheckSets.FindRepoRoot(AppContext.BaseDirectory);
        var baseline = Directory.GetFiles(Path.Combine(root, "tests", "grading-checks", "results"), "*.json")
            .Select(path => JsonSerializer.Deserialize<GradingResult>(File.ReadAllText(path), GradingResult.Json)!)
            .Where(result => result.Accepted
                && result.PromptVersion == BaselineGate.BaselinePromptVersion
                && result.ModelId == BaselineGate.BaselineModelId)
            .MaxBy(result => result.AcceptedAt);

        Assert.NotNull(baseline);
        Assert.Equal(ScoreCheckRules.OverallTolerance, Math.Max(1.0m, (decimal)(baseline.NoiseLimit ?? 0)));
    }
}
