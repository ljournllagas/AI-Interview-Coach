using InterviewCoach.Application.Interviews;
using InterviewCoach.Infrastructure.CareerProfiles;

namespace InterviewCoach.Infrastructure.AnswerCoach;

public static class AnswerCoachScore
{
    // The same rubric-weighted mean as ReportValidation, at 2 places; null when nothing is assessed.
    public static decimal? Weighted(
        IReadOnlyList<EvaluationDimension> dimensions,
        IReadOnlyList<RubricDimension> rubric)
    {
        var assessed = dimensions
            .Where(dimension => dimension.Assessed)
            .Select(dimension => (
                Score: dimension.Score!.Value,
                rubric.First(item => item.Key == dimension.Key).Weight))
            .ToList();
        if (assessed.Count == 0)
        {
            return null;
        }

        var totalWeight = assessed.Sum(item => item.Weight);
        return totalWeight <= 0m
            ? 0m
            : Math.Round(
                assessed.Sum(item => item.Weight * item.Score) / totalWeight,
                2,
                MidpointRounding.AwayFromZero);
    }
}
