using System.Text.RegularExpressions;

namespace InterviewCoach.Infrastructure.Interviews;

public static partial class CodingExerciseTemplates
{
    public const string CodeWritingGuidance =
        "Question type codeWriting: write a short, realistic C# coding exercise (for example ask the candidate to implement, complete or fix a method or class). "
        + "State the expected behaviour and constraints, and include a short starter signature when useful. "
        + "Ask the candidate to write C# in the editor and to explain edge cases and tests. "
        + "The code is reviewed statically and is not compiled or run, and tests are not executed.";

    public const string PythonCodeWritingGuidance =
        "Question type codeWriting: write a short, realistic Python coding exercise (for example ask the candidate to implement, complete or fix a function or class). "
        + "State the expected behaviour and constraints, and include a short starter signature when useful. "
        + "Ask the candidate to write Python in the editor and to explain edge cases and tests. "
        + "The code is reviewed statically and is not compiled or run, and tests are not executed.";

    public const string PythonSnippetGuidance =
        "A question may include a short Python (or other non-C#) code snippet in the question text and ask the candidate to read, review or discuss it in prose. "
        + "There is no code editor or execution for that snippet; the candidate discusses it in prose only.";

    private static readonly HashSet<string> StaticReviewQuestionTypes =
        new(["codeWriting", "codeReading", "diagnoseDebug"], StringComparer.Ordinal);

    public static string CodeWritingGuidanceFor(string? language) =>
        string.Equals(language?.Trim(), "python", StringComparison.OrdinalIgnoreCase)
            ? PythonCodeWritingGuidance
            : CodeWritingGuidance;

    public static bool RequiresStaticReview(string? questionType, string? question = null, string? answer = null) =>
        (questionType is not null && StaticReviewQuestionTypes.Contains(questionType))
        || ContainsCode(question)
        || ContainsCode(answer);

    public static bool ContainsCode(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        return text.Contains("```", StringComparison.Ordinal)
            || text.Contains("~~~", StringComparison.Ordinal)
            || InlineCode().IsMatch(text)
            || CodeDeclaration().IsMatch(text)
            || BracesOrArrow().IsMatch(text)
            || CodeStatement().IsMatch(text);
    }

    [GeneratedRegex("`[^`\\r\\n]+`", RegexOptions.CultureInvariant)]
    private static partial Regex InlineCode();

    [GeneratedRegex(
        @"(?m)(^\s*(public|private|protected|internal)\s+(?:(?:static|async|virtual|override|sealed|abstract|partial|readonly|const|extern|unsafe|new)\s+)*[\w<>\[\],.?]+\s+\w+\s*[({;=]|^\s*(?:class|interface|struct|record|enum)\s+[A-Z]\w*\s*(?:\{|\(|:|$)|^\s*class\s+\w+\s*(?:\([^)\r\n]*\))?\s*:|^\s*(?:async\s+)?def\s+\w+\s*\(|\bfunction\s+\w+\s*\(|^\s*(?:import|from)\s+[\w.]+|^\s*using\s+[\w.]+\s*;)",
        RegexOptions.CultureInvariant)]
    private static partial Regex CodeDeclaration();

    [GeneratedRegex(@"[\{\}]|=>", RegexOptions.CultureInvariant)]
    private static partial Regex BracesOrArrow();

    [GeneratedRegex(
        @"(?m)(^\s*(return|if|for|foreach|while|switch|try|catch|throw)\b.*[;{]|\b\w+(?:\.\w+)*\s*\([^()\r\n]*\)\s*;|\b\w+\s*=\s*[^=\r\n]+;)",
        RegexOptions.CultureInvariant)]
    private static partial Regex CodeStatement();
}
