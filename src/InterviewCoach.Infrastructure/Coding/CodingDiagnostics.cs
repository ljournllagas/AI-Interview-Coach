using System.Text;
using System.Text.RegularExpressions;

namespace InterviewCoach.Infrastructure.Coding;

public enum BuildFailureKind
{
    CompileError,
    Infrastructure,
}

public static partial class CodingDiagnostics
{
    public const int MaxOutputBytes = 10_000;
    public const int MaxErrorCharacters = 2_000;
    public const int MaxMessageCharacters = 300;

    [GeneratedRegex(@"^\s*10\.\d+\.\d+", RegexOptions.Multiline)]
    private static partial Regex DotnetSdkPattern();

    [GeneratedRegex(@"Python\s+(\d+)\.(\d+)")]
    private static partial Regex PythonVersionPattern();

    [GeneratedRegex(@"\berror\s+(NETSDK|MSB|NU|DOTNET_)[A-Z0-9_]*\d*|It was not possible to find any installed \.NET SDK|The SDK '[^']+' (cannot|could not) be found|not recognized as an internal or external command|The system cannot find the file specified|dotnet: not found|No such file or directory", RegexOptions.IgnoreCase)]
    private static partial Regex InfrastructurePattern();

    [GeneratedRegex(@"\berror\s+(CS|SYSLIB)\d+", RegexOptions.IgnoreCase)]
    private static partial Regex CompilerErrorPattern();

    public static bool IsSupportedDotnetSdk(string output) => DotnetSdkPattern().IsMatch(output);

    public static bool IsSupportedPythonVersion(string output)
    {
        var match = PythonVersionPattern().Match(output);
        if (!match.Success)
        {
            return false;
        }

        return int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) >= 3
            && (int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) > 3
                || int.Parse(match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture) >= 11);
    }

    public static BuildFailureKind ClassifyBuildFailure(string output)
    {
        if (CompilerErrorPattern().IsMatch(output))
        {
            return BuildFailureKind.CompileError;
        }

        if (InfrastructurePattern().IsMatch(output))
        {
            return BuildFailureKind.Infrastructure;
        }

        return output.Contains(" error ", StringComparison.OrdinalIgnoreCase)
            ? BuildFailureKind.CompileError
            : BuildFailureKind.Infrastructure;
    }

    public static string SanitizeBuildError(string output, string tempDirectory, string candidateFile, string harnessFile)
    {
        var lines = output.ReplaceLineEndings("\n").Split('\n')
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(line => ReplacePaths(line, tempDirectory))
            .ToList();
        var candidateLines = lines.Where(line => line.Contains(candidateFile, StringComparison.OrdinalIgnoreCase)).ToList();
        var harnessReferenced = lines.Any(line => line.Contains(harnessFile, StringComparison.OrdinalIgnoreCase));
        if (candidateLines.Count > 0)
        {
            var message = harnessReferenced
                ? string.Join("\n", candidateLines.Where(line => !line.Contains(harnessFile, StringComparison.OrdinalIgnoreCase)))
                : string.Join("\n", candidateLines);
            if (!string.IsNullOrWhiteSpace(message))
            {
                return TruncateSurrogateSafe(message, MaxErrorCharacters);
            }
        }

        if (harnessReferenced)
        {
            return "Solution could not be compiled.";
        }

        var sanitized = string.Join("\n", lines.Where(line => !line.Contains(harnessFile, StringComparison.OrdinalIgnoreCase)));
        return TruncateSurrogateSafe(
            string.IsNullOrWhiteSpace(sanitized) ? "Solution could not be compiled." : sanitized,
            MaxErrorCharacters);
    }

    public static string SanitizePythonCompileError(string output, string tempDirectory)
    {
        var line = output.ReplaceLineEndings("\n").Split('\n')
            .Select(item => ReplacePaths(item, tempDirectory).Trim())
            .LastOrDefault(item => item.Length > 0)
            ?? "Python syntax error.";
        return TruncateSurrogateSafe(line, MaxErrorCharacters);
    }

    public static string SanitizeRuntimeError(string output, string tempDirectory, string harnessFile)
    {
        var rawLines = output.ReplaceLineEndings("\n").Split('\n');
        var kept = new List<string>();
        var keepSourceLine = false;
        foreach (var raw in rawLines)
        {
            var line = ReplacePaths(raw, tempDirectory);
            var trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                keepSourceLine = false;
                continue;
            }

            if (trimmed.StartsWith("File \"", StringComparison.Ordinal))
            {
                keepSourceLine = !line.Contains(harnessFile, StringComparison.OrdinalIgnoreCase);
                if (keepSourceLine)
                {
                    kept.Add(line);
                }

                continue;
            }

            if (raw.StartsWith("    ", StringComparison.Ordinal))
            {
                if (keepSourceLine)
                {
                    kept.Add(line);
                }

                keepSourceLine = false;
                continue;
            }

            keepSourceLine = false;
            if (!line.Contains(harnessFile, StringComparison.OrdinalIgnoreCase))
            {
                kept.Add(line);
            }
        }

        if (kept.Count == 0)
        {
            return "Runtime error.";
        }

        return TruncateSurrogateSafe(string.Join("\n", kept), MaxErrorCharacters);
    }

    public static string TruncateMessage(string? message) =>
        TruncateSurrogateSafe((message ?? string.Empty).Trim(), MaxMessageCharacters);

    public static byte[] TruncateUtf8Bytes(byte[] bytes, int maxBytes)
    {
        var index = 0;
        while (index < bytes.Length)
        {
            var lead = bytes[index];
            var length = lead < 0x80 ? 1
                : (lead & 0xE0) == 0xC0 ? 2
                : (lead & 0xF0) == 0xE0 ? 3
                : (lead & 0xF8) == 0xF0 ? 4
                : 1;
            if (index + length > bytes.Length || index + length > maxBytes)
            {
                break;
            }

            var valid = true;
            for (var offset = 1; offset < length; offset++)
            {
                if ((bytes[index + offset] & 0xC0) != 0x80)
                {
                    valid = false;
                    break;
                }
            }

            index += valid ? length : 1;
        }

        return bytes[..index];
    }

    public static string DecodeBounded(byte[] bytes)
    {
        var truncated = TruncateUtf8Bytes(bytes, MaxOutputBytes);
        return new UTF8Encoding(false, false).GetString(truncated);
    }

    public static string TruncateSurrogateSafe(string? value, int limit)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (value.Length <= limit)
        {
            return value;
        }

        var length = Math.Max(0, limit - 1);
        if (length > 0 && char.IsHighSurrogate(value[length - 1]))
        {
            length--;
        }

        return value[..length] + ".";
    }

    private static string ReplacePaths(string value, string tempDirectory) =>
        value.Replace(tempDirectory, "solution", StringComparison.OrdinalIgnoreCase)
            .Replace(tempDirectory.Replace('\\', '/'), "solution", StringComparison.OrdinalIgnoreCase)
            .Replace(tempDirectory.Replace('/', '\\'), "solution", StringComparison.OrdinalIgnoreCase);
}
