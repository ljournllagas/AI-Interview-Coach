using InterviewCoach.Application.Coding;

namespace InterviewCoach.Infrastructure.Coding;

public static class CodingReviewValidation
{
    public const int MaxSummary = 800;
    public const int MaxRootCause = 1200;
    public const int MaxSuggestion = 300;
    public const int MaxNextStep = 300;
    public const int MaxSuggestions = 5;
    public const int MaxNextSteps = 5;

    public static CodingReviewContent? Normalize(CodingReviewModel? model)
    {
        if (model is null)
        {
            return null;
        }

        var summary = CodingReviewPrompts.Truncate((model.Summary ?? string.Empty).Trim(), MaxSummary);
        if (summary.Length == 0)
        {
            return null;
        }

        var rootCause = CodingReviewPrompts.Truncate((model.RootCause ?? string.Empty).Trim(), MaxRootCause);
        var suggestions = NormalizeList(model.Suggestions, MaxSuggestions, MaxSuggestion);
        var nextSteps = NormalizeList(model.NextSteps, MaxNextSteps, MaxNextStep);
        if (suggestions.Length == 0 && nextSteps.Length == 0)
        {
            return null;
        }

        return new CodingReviewContent(summary, rootCause, suggestions, nextSteps);
    }

    private static string[] NormalizeList(IReadOnlyList<string?>? values, int maxItems, int maxLength)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in values ?? [])
        {
            if (raw is null) continue;
            var value = CodingReviewPrompts.Truncate(raw.Trim(), maxLength);
            if (value.Length == 0 || !seen.Add(value)) continue;
            result.Add(value);
            if (result.Count == maxItems) break;
        }

        return result.ToArray();
    }
}
