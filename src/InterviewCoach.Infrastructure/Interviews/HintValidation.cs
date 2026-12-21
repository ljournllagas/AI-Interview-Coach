using System.Text.RegularExpressions;

namespace InterviewCoach.Infrastructure.Interviews;

// Normalizes hint output and rejects blank, overlong or score/rubric-leaking text.
public static partial class HintValidation
{
    public static string? Normalize(HintModel? model)
    {
        var raw = model?.Hint;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var text = LineBreak().Replace(raw, "\n").Trim();
        text = ExtraBlankLines().Replace(text, "\n\n");
        if (text.Length == 0 || text.Length > HintPrompts.MaxHintCharacters)
        {
            return null;
        }

        return Leak().IsMatch(text) ? null : text;
    }

    [GeneratedRegex(@"\r\n|\r|\n", RegexOptions.CultureInvariant)]
    private static partial Regex LineBreak();

    [GeneratedRegex(@"\n{3,}", RegexOptions.CultureInvariant)]
    private static partial Regex ExtraBlankLines();

    [GeneratedRegex(
        @"\brubric\b|\b(?:overall|weighted|dimension|final)\s+score\b|\bjudged\s+level\b|\bevaluation\s+directive\b|\bhidden\s+plan\b|\b(?:10|[0-9])(?:\.\d)?\s*/\s*10\b|\b(?:score|grade)\s*(?:of|is|:)?\s*\d+(?:\.\d+)?\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Leak();
}
