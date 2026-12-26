namespace InterviewCoach.Application.Interviews;

/// <summary>Says whether two AI checks of one answer agree.</summary>
public static class ScoreCheckRules
{
    // max(1.0, noise limit of the grading check baseline); ScoreCheckRulesTests holds it to the committed result.
    public const decimal OverallTolerance = 1.0m;
    private const int DimensionTolerance = 2;

    public const string Agree = "agree";
    public const string Differ = "differ";
    public const string NotComparable = "not_comparable";

    public static (decimal? First, decimal? Second, string Agreement) Compare(
        IReadOnlyList<EvaluationDimension> first,
        IReadOnlyList<EvaluationDimension> second,
        IReadOnlyDictionary<string, decimal> weights)
    {
        var secondScores = second
            .Where(item => item is { Assessed: true, Score: not null })
            .ToDictionary(item => item.Key, item => item.Score!.Value, StringComparer.Ordinal);

        decimal firstSum = 0, secondSum = 0, weightSum = 0;
        var apart = false;
        foreach (var item in first)
        {
            if (item is not { Assessed: true, Score: { } score }
                || !secondScores.TryGetValue(item.Key, out var other)
                || !weights.TryGetValue(item.Key, out var weight))
            {
                continue;
            }

            firstSum += score * weight;
            secondSum += other * weight;
            weightSum += weight;
            apart |= Math.Abs(score - other) >= DimensionTolerance;
        }

        if (weightSum == 0)
        {
            return (null, null, NotComparable);
        }

        var firstOverall = Math.Round(firstSum / weightSum, 2, MidpointRounding.AwayFromZero);
        var secondOverall = Math.Round(secondSum / weightSum, 2, MidpointRounding.AwayFromZero);
        var agree = !apart && Math.Abs(firstOverall - secondOverall) < OverallTolerance;
        return (firstOverall, secondOverall, agree ? Agree : Differ);
    }
}
