using System.Text.RegularExpressions;

namespace InterviewCoach.Infrastructure.Interviews;

public sealed record PrepBriefCompetencyOption(
    string Key,
    string DisplayName,
    string Description,
    string LevelExpectations,
    int SortOrder);

public static partial class PrepBriefCompetencyMatcher
{
    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "with", "that", "this", "from", "have", "your", "about", "when", "what",
        "which", "into", "over", "under", "their", "there", "where", "would",
        "should", "could",
    };

    public static PrepBriefCompetencyOption? Match(
        string question,
        IReadOnlyList<PrepBriefCompetencyOption> options)
    {
        if (options.Count == 0)
        {
            return null;
        }

        var questionTokens = Tokens(question);
        var best = options
            .OrderBy(option => option.SortOrder)
            .Select(option => new
            {
                Option = option,
                Score = Tokens($"{option.DisplayName} {option.Description}").Count(questionTokens.Contains),
            })
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Option.SortOrder)
            .First();
        return best.Score == 0 ? null : best.Option;
    }

    private static HashSet<string> Tokens(string text) =>
        TokenPattern()
            .Matches(text.ToLowerInvariant())
            .Select(match => match.Value)
            .Where(token => token.Length >= 4 && !StopWords.Contains(token))
            .ToHashSet(StringComparer.Ordinal);

    [GeneratedRegex("[a-z0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex TokenPattern();
}
