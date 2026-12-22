namespace InterviewCoach.Application.Explainer;

public static class ExplainerRules
{
    public const int MaxTitleCharacters = 500;
    public const int MaxOneWinCharacters = 500;
    public const int MaxBodyCharacters = 4000;
    public const int MaxSectionCharacters = 3000;
    public const int MaxQuestionCharacters = 2000;
    public const int MaxModelAnswerCharacters = 4000;
    public const int MaxRubricSignalCharacters = 1000;
    public const int MaxSourceCharacters = 6000;
    public const int MaxExplanationCharacters = 2000;
    public const int MaxCitationLabelCharacters = 240;
    public const int MaxSectionLabelCharacters = 120;
    public const int MaxCitations = 4;

    public static ExplainerCitation CreateCitation(string kind, string sourceId, string? rawLabel)
    {
        var label = rawLabel?.Trim() ?? string.Empty;
        if (label.Length > 0)
        {
            label = label.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ');
        }

        label = Truncate(label, MaxCitationLabelCharacters, ".");
        return new ExplainerCitation(kind, sourceId, label);
    }

    public static bool TryNormalizeMode(string? raw, out string mode)
    {
        var trimmed = raw?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            mode = string.Empty;
            return false;
        }

        if (trimmed is ExplainerModes.Simpler or ExplainerModes.Example or ExplainerModes.Why)
        {
            mode = trimmed;
            return true;
        }

        mode = string.Empty;
        return false;
    }

    public static IReadOnlyList<ExplainerSection> SplitLessonSections(string? bodyMarkdown)
    {
        var normalized = (bodyMarkdown ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        var inFence = false;
        var introLines = new List<string>();
        var headingBlocks = new List<(string Label, List<string> Lines)>();
        List<string>? currentLines = null;
        string? currentLabel = null;

        foreach (var line in normalized.Split('\n'))
        {
            var trimmedStart = line.TrimStart();
            var isFence = trimmedStart.StartsWith("```", StringComparison.Ordinal)
                || trimmedStart.StartsWith("~~~", StringComparison.Ordinal);
            if (isFence)
            {
                inFence = !inFence;
                AppendLine(line);
                continue;
            }

            if (!inFence && IsHeading(line))
            {
                if (currentLines is not null)
                {
                    headingBlocks.Add((currentLabel!, currentLines));
                }

                currentLabel = Truncate(HeadingText(line), MaxSectionLabelCharacters, "…");
                currentLines = [line];
                continue;
            }

            AppendLine(line);
        }

        void AppendLine(string line)
        {
            if (currentLines is not null)
            {
                currentLines.Add(line);
            }
            else
            {
                introLines.Add(line);
            }
        }

        if (currentLines is not null)
        {
            headingBlocks.Add((currentLabel!, currentLines));
        }

        if (headingBlocks.Count == 0)
        {
            return [];
        }

        var sections = new List<ExplainerSection>();
        if (introLines.Any(line => line.Trim().Length > 0))
        {
            sections.Add(new ExplainerSection(sections.Count, "Introduction", TrimBlankLines(introLines)));
        }

        foreach (var block in headingBlocks)
        {
            sections.Add(new ExplainerSection(sections.Count, block.Label, TrimBlankLines(block.Lines)));
        }

        return sections;
    }

    private static bool IsHeading(string line)
    {
        var hashes = 0;
        while (hashes < line.Length && line[hashes] == '#')
        {
            hashes++;
        }

        if (hashes is < 1 or > 6)
        {
            return false;
        }

        var index = hashes;
        var separator = false;
        while (index < line.Length && (line[index] == ' ' || line[index] == '\t'))
        {
            separator = true;
            index++;
        }

        return separator && index < line.Length && !char.IsWhiteSpace(line[index]);
    }

    private static string HeadingText(string line)
    {
        var index = 0;
        while (index < line.Length && line[index] == '#')
        {
            index++;
        }

        while (index < line.Length && (line[index] == ' ' || line[index] == '\t'))
        {
            index++;
        }

        var text = line[index..].TrimEnd();
        var runStart = text.Length;
        while (runStart > 0 && text[runStart - 1] == '#')
        {
            runStart--;
        }

        if (runStart < text.Length && runStart > 0 && (text[runStart - 1] == ' ' || text[runStart - 1] == '\t'))
        {
            text = text[..runStart].TrimEnd();
        }

        return text;
    }

    private static string TrimBlankLines(IReadOnlyList<string> lines)
    {
        var start = 0;
        while (start < lines.Count && lines[start].Trim().Length == 0)
        {
            start++;
        }

        var end = lines.Count - 1;
        while (end >= start && lines[end].Trim().Length == 0)
        {
            end--;
        }

        if (end < start)
        {
            return string.Empty;
        }

        return string.Join("\n", lines.Skip(start).Take(end - start + 1));
    }

    private static string Truncate(string value, int limit, string suffix)
    {
        if (value.Length <= limit)
        {
            return value;
        }

        var length = Math.Max(0, limit - 1);
        if (length > 0 && char.IsHighSurrogate(value[length - 1]))
        {
            length--;
        }

        return value[..length] + suffix;
    }
}
