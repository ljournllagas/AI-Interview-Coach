using InterviewCoach.Application.Interviews;
using InterviewCoach.Infrastructure.AnswerCoach;
using InterviewCoach.Infrastructure.CareerProfiles;

namespace InterviewCoach.UnitTests.AnswerCoach;

public sealed class AnswerCoachScoreTests
{
    [Theory]
    // 0.2 * 8 + 0.1 * 5 = 2.1 over 0.3 = 7: the unassessed dimension's weight does not count.
    [InlineData(8, 5, null, "7.00")]
    // (0.2 * 8 + 0.1 * 7) / 0.3 = 7.666... rounds up.
    [InlineData(8, 7, null, "7.67")]
    [InlineData(8, null, null, "8.00")]
    public void Weighted_score_is_the_rubric_weighted_mean_of_the_assessed_dimensions(
        int? a,
        int? b,
        int? c,
        string expected) =>
        Assert.Equal(
            decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture),
            AnswerCoachScore.Weighted([Dimension("a", a), Dimension("b", b), Dimension("c", c)], Rubric(0.2m, 0.1m, 0.7m)));

    [Fact]
    public void Weighted_score_rounds_midpoints_away_from_zero() =>
        // (0.025 * 2 + 0.975 * 1) / 1 = 1.025, which banker's rounding would turn into 1.02.
        Assert.Equal(1.03m, AnswerCoachScore.Weighted([Dimension("a", 2), Dimension("b", 1)], Rubric(0.025m, 0.975m)));

    [Fact]
    public void Weighted_score_is_null_when_no_dimension_is_assessed() =>
        Assert.Null(AnswerCoachScore.Weighted([Dimension("a", null), Dimension("b", null)], Rubric(0.5m, 0.5m)));

    private static EvaluationDimension Dimension(string key, int? score) =>
        new(key, key, score, score is not null, score is null ? string.Empty : "Evidence.");

    private static List<RubricDimension> Rubric(params decimal[] weights) =>
        weights
            .Select((weight, index) => new RubricDimension(
                ((char)('a' + index)).ToString(),
                "Dimension",
                weight,
                "Evidence.",
                new Dictionary<string, string>()))
            .ToList();
}
