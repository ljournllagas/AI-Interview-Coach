using System.Text.Json;
using InterviewCoach.Application.Coding;

namespace InterviewCoach.Infrastructure.PrepBriefs;

public static class CodingAttemptDetail
{
    public static string Build(string? feedbackJson, string? resultJson)
    {
        if (!string.IsNullOrWhiteSpace(feedbackJson))
        {
            try
            {
                using var feedback = JsonDocument.Parse(feedbackJson);
                if (feedback.RootElement.ValueKind == JsonValueKind.Object
                    && feedback.RootElement.TryGetProperty("summary", out var summaryElement)
                    && summaryElement.ValueKind == JsonValueKind.String)
                {
                    var summary = Collapse(summaryElement.GetString());
                    if (summary.Length > 0)
                    {
                        return summary;
                    }
                }
            }
            catch (JsonException)
            {
                // Malformed feedback falls through to result-derived detail.
            }
        }

        if (string.IsNullOrWhiteSpace(resultJson))
        {
            return string.Empty;
        }

        try
        {
            using var result = JsonDocument.Parse(resultJson);
            if (result.RootElement.ValueKind != JsonValueKind.Object)
            {
                return string.Empty;
            }

            if (result.RootElement.TryGetProperty("tests", out var testsElement)
                && testsElement.ValueKind == JsonValueKind.Array)
            {
                var names = new List<string>();
                foreach (var item in testsElement.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object
                        || !item.TryGetProperty("passed", out var passedElement)
                        || passedElement.ValueKind != JsonValueKind.False
                        || !item.TryGetProperty("name", out var nameElement)
                        || nameElement.ValueKind != JsonValueKind.String)
                    {
                        continue;
                    }

                    var name = (nameElement.GetString() ?? string.Empty).Trim();
                    if (name.Length == 0)
                    {
                        continue;
                    }

                    names.Add(PrepBriefPrompts.Truncate(name, 300));
                    if (names.Count == 2)
                    {
                        break;
                    }
                }

                if (names.Count > 0)
                {
                    return Collapse(string.Join("; ", names));
                }
            }

            foreach (var property in new[] { "compileError", "runtimeError" })
            {
                if (!result.RootElement.TryGetProperty(property, out var errorElement)
                    || errorElement.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                var line = FirstNonSourceLine(errorElement.GetString());
                if (line.Length > 0)
                {
                    return line;
                }
            }
        }
        catch (JsonException)
        {
            // Malformed result contributes no detail.
        }

        return string.Empty;
    }

    private static string FirstNonSourceLine(string? error)
    {
        if (string.IsNullOrWhiteSpace(error))
        {
            return string.Empty;
        }

        foreach (var rawLine in error.ReplaceLineEndings("\n").Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(rawLine))
            {
                continue;
            }

            if (char.IsWhiteSpace(rawLine[0]))
            {
                continue;
            }

            var trimmed = rawLine.Trim();
            if (trimmed.StartsWith("Traceback", StringComparison.Ordinal)
                || trimmed.StartsWith("File \"", StringComparison.Ordinal))
            {
                continue;
            }

            return Collapse(trimmed);
        }

        return string.Empty;
    }

    private static string Collapse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return string.Join(" ", value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
