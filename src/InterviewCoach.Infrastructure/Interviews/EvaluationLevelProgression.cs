using System.Text.Json;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Interviews;

public static class EvaluationLevelProgression
{
    private static readonly string[] Levels = ["junior", "mid", "senior", "architect"];

    public static string Next(string currentLevel, decimal? averageScore)
    {
        var normalized = Levels.FirstOrDefault(level =>
            string.Equals(level, currentLevel?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "mid";
        var index = Array.IndexOf(Levels, normalized);
        if (averageScore is >= 8m)
        {
            index = Math.Min(index + 1, Levels.Length - 1);
        }
        else if (averageScore is <= 4m)
        {
            index = Math.Max(index - 1, 0);
        }

        return Levels[index];
    }

    public static decimal? AverageAssessedScore(string? scoresJson)
    {
        if (string.IsNullOrWhiteSpace(scoresJson))
        {
            return null;
        }

        try
        {
            var scores = JsonSerializer.Deserialize<EvaluationScores>(
                scoresJson,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            var dimensions = scores?.Dimensions;
            if (dimensions is null)
            {
                return null;
            }

            var values = dimensions
                .Where(dimension => dimension is not null && dimension.Assessed && dimension.Score is not null)
                .Select(dimension => (decimal)dimension!.Score!.Value)
                .ToList();
            return values.Count == 0 ? null : values.Average();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal static async Task<string> AiAssessedLevelAsync(
        AppDbContext db,
        Guid interviewId,
        int currentSequence,
        CancellationToken ct)
    {
        var prior = await (
            from evaluation in db.AnswerEvaluations.AsNoTracking()
            join turn in db.InterviewTurns.AsNoTracking() on evaluation.TurnId equals turn.Id
            where evaluation.InterviewId == interviewId && turn.Sequence < currentSequence
                // A behavioral score says nothing about the technical level.
                && !turn.CompetencyKey.StartsWith(BehavioralThemes.Prefix)
            orderby turn.Sequence descending
            select new { evaluation.JudgedLevel, evaluation.Scores }).FirstOrDefaultAsync(ct);
        if (prior is null)
        {
            return InterviewTargetLevels.Mid;
        }

        var average = AverageAssessedScore(prior.Scores);
        return average is null
            ? prior.JudgedLevel
            : Next(prior.JudgedLevel, average);
    }

    private sealed record EvaluationScores(IReadOnlyList<EvaluationDimension?>? Dimensions);
}
