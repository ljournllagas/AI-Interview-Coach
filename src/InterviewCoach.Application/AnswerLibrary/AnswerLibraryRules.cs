using System.Text;
using InterviewCoach.Application.Search;

namespace InterviewCoach.Application.AnswerLibrary;

public static class AnswerLibraryRules
{
    public const int MaxItemsPerSource = 20;
    public const int TitleMaxLength = 120;
    public const int PreviewMaxLength = 240;

    public static string ClipTitle(string? raw) => Clip(raw, TitleMaxLength);

    public static string ClipPreview(string? raw) => Clip(raw, PreviewMaxLength);

    private static string Clip(string? raw, int max)
    {
        var normalized = Normalize(raw);
        if (normalized.Length == 0)
        {
            return string.Empty;
        }

        var runes = normalized.EnumerateRunes().ToArray();
        if (runes.Length <= max)
        {
            return normalized;
        }

        const char ellipsis = '…';
        var limit = max - 1;
        var length = limit;
        while (length > 0 && Rune.IsWhiteSpace(runes[length - 1]))
        {
            length--;
        }

        // Keep the cut at a word boundary when the prefix ends mid-word; hard-cut long single words.
        if (length > 0 && !Rune.IsWhiteSpace(runes[length]))
        {
            var boundary = length - 1;
            while (boundary >= 0 && !Rune.IsWhiteSpace(runes[boundary]))
            {
                boundary--;
            }

            if (boundary > 0)
            {
                length = boundary;
                while (length > 0 && Rune.IsWhiteSpace(runes[length - 1]))
                {
                    length--;
                }
            }
        }

        var builder = new StringBuilder();
        for (var index = 0; index < length; index++)
        {
            builder.Append(runes[index].ToString());
        }

        builder.Append(ellipsis);
        return builder.ToString();
    }

    private static string Normalize(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        var pendingSpace = false;
        foreach (var rune in raw.EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (SearchRules.IsDisallowedControlOrFormat(rune))
            {
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(rune.ToString());
        }

        return builder.ToString();
    }
}
