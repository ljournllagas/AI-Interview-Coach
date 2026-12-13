using System.Text;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;

namespace InterviewCoach.Infrastructure.Interviews;

public static class VoiceSummary
{
    public const int MaxLength = 2000;

    private const int MaxQuestionLength = 300;

    private const int MaxAnswerLength = 400;

    private static readonly InterviewPlanner Planner = new();

    public static string Build(Interview interview, IReadOnlyList<InterviewTurn> turns)
    {
        var plan = Planner.Parse(interview.Plan);
        var coveredKeys = turns
            .Select(turn => turn.CompetencyKey)
            .Distinct(StringComparer.Ordinal)
            .ToHashSet(StringComparer.Ordinal);
        var coveredNames = plan.Competencies
            .Where(competency => coveredKeys.Contains(competency.Key))
            .Select(competency => competency.DisplayName)
            .ToList();
        var coverage = coveredNames.Count == 0
            ? $"Coverage: 0 of {plan.Competencies.Count} competencies covered yet."
            : $"Coverage: {coveredNames.Count} of {plan.Competencies.Count} competencies covered ({string.Join(", ", coveredNames)}).";

        var recent = turns.OrderBy(turn => turn.Sequence).TakeLast(4).ToList();
        var overhead = VoicePrompts.BeginMarker.Length + VoicePrompts.EndMarker.Length + coverage.Length + (recent.Count * 24) + 16;
        var excerptBudget = Math.Max(0, MaxLength - overhead);
        var perTurn = recent.Count == 0 ? 0 : excerptBudget / recent.Count;
        var questionCap = Math.Min(MaxQuestionLength, perTurn * 3 / 7);
        var answerCap = Math.Min(MaxAnswerLength, perTurn * 4 / 7);

        var builder = new StringBuilder();
        builder.AppendLine(VoicePrompts.BeginMarker);
        builder.AppendLine(coverage);

        foreach (var turn in recent)
        {
            var question = Truncate(VoicePrompts.StripMarkers(turn.Question), questionCap);
            var answer = Truncate(VoicePrompts.StripMarkers(turn.Answer ?? string.Empty), answerCap);
            builder.AppendLine($"Turn {turn.Sequence}: Q: {question} A: {answer}");
        }

        builder.AppendLine(VoicePrompts.EndMarker);
        var summary = builder.ToString().TrimEnd();
        if (summary.Length <= MaxLength)
        {
            return summary;
        }

        var end = VoicePrompts.EndMarker;
        return summary[..(MaxLength - end.Length)] + end;
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
