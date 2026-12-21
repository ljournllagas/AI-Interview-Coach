using System.Text;
using System.Text.Json;

namespace InterviewCoach.Application.Coding;

public sealed record CodingExample(string Input, string Output, string Explanation);

public sealed record CodingChallengeLearning(
    string ChallengeKey,
    IReadOnlyList<CodingExample> Examples,
    IReadOnlyList<string> Hints,
    string Explanation,
    string TimeComplexity,
    string SpaceComplexity);

public static class CodingLearningCatalog
{
    private const string ThrowsPrefix = "throws ";
    private const int MaxChallengeKeyLength = 120;
    private const int MaxInputLength = 300;
    private const int MaxOutputLength = 300;
    private const int MaxExampleExplanationLength = 400;
    private const int MaxHintLength = 400;
    private const int MaxExplanationLength = 1200;
    private const int MaxComplexityLength = 80;
    private const int MinLeakLineLength = 24;

    private static readonly HashSet<string> AllowedExceptionNames = new(StringComparer.Ordinal)
    {
        "ArgumentException",
        "ArgumentNullException",
        "ArgumentOutOfRangeException",
        "ValueError",
        "LookupError",
    };

    private static readonly string[] ForbiddenTokens = ["harness", "referenceSolution", "entryPoint"];

    public static IReadOnlyList<CodingChallengeLearning> Entries { get; } = [];

    public static CodingChallengeLearning? Find(string key)
    {
        var entry = Entries.FirstOrDefault(item => string.Equals(item.ChallengeKey, key, StringComparison.Ordinal));
        return entry is null ? null : Normalize(entry);
    }

    public static CodingChallengeLearning Get(string key) =>
        Find(key) ?? throw new KeyNotFoundException($"Unknown coding challenge '{key}'.");

    public static CodingChallengeLearning Normalize(CodingChallengeLearning learning)
    {
        var examples = learning.Examples
            .Select(example => example with { Output = NormalizeOutput(learning.ChallengeKey, example.Output) })
            .ToList();
        return learning with { Examples = examples };
    }

    private static string NormalizeOutput(string challengeKey, string? output)
    {
        if (output is null)
        {
            throw new InvalidOperationException($"Coding challenge '{challengeKey}' has an example output that is not valid JSON.");
        }

        if (output.Trim().StartsWith(ThrowsPrefix, StringComparison.Ordinal))
        {
            return output;
        }

        try
        {
            using var document = JsonDocument.Parse(output);
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream))
            {
                document.RootElement.WriteTo(writer);
            }

            return Encoding.UTF8.GetString(stream.ToArray());
        }
        catch (JsonException)
        {
            throw new InvalidOperationException($"Coding challenge '{challengeKey}' has an example output that is not valid JSON.");
        }
    }

    public static void ValidateCatalog() =>
        ValidateCatalog(
            Entries,
            CodingChallengeCatalog.Challenges.Select(challenge => CodingChallengeCatalog.Get(challenge.Key)).ToList());

    public static void ValidateCatalog(IReadOnlyList<CodingChallengeLearning> learnings, IReadOnlyList<CatalogEntry> challenges)
    {
        if (learnings is null || challenges is null)
        {
            throw new InvalidOperationException("Coding learning catalog must provide learnings and challenges.");
        }

        if (learnings.Any(learning => learning is null))
        {
            throw new InvalidOperationException("Coding learning catalog entries must not be null.");
        }

        for (var index = 1; index < learnings.Count; index++)
        {
            var previous = learnings[index - 1].ChallengeKey ?? string.Empty;
            var current = learnings[index].ChallengeKey ?? string.Empty;
            if (string.CompareOrdinal(previous, current) >= 0)
            {
                throw new InvalidOperationException($"Coding challenge '{current}' learning entries must be strictly ordered by challenge key.");
            }
        }

        var challengeKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var challenge in challenges)
        {
            if (!challengeKeys.Add(challenge.Challenge.Key))
            {
                throw new InvalidOperationException($"Coding challenge '{challenge.Challenge.Key}' is duplicated in the challenge catalog.");
            }
        }

        var learningKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var learning in learnings)
        {
            var key = learning.ChallengeKey ?? string.Empty;
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new InvalidOperationException("Coding challenge learning entries require a non-blank challenge key.");
            }

            if (!challengeKeys.Contains(key))
            {
                throw new InvalidOperationException($"Coding challenge '{key}' learning entry does not match a catalog challenge.");
            }

            if (!learningKeys.Add(key))
            {
                throw new InvalidOperationException($"Coding challenge '{key}' has duplicate learning content.");
            }
        }

        foreach (var challenge in challenges)
        {
            if (!learningKeys.Contains(challenge.Challenge.Key))
            {
                throw new InvalidOperationException($"Coding challenge '{challenge.Challenge.Key}' is missing learning content.");
            }
        }

        var challengesByKey = challenges.ToDictionary(challenge => challenge.Challenge.Key, StringComparer.Ordinal);
        foreach (var learning in learnings)
        {
            ValidateLearning(learning, challengesByKey[learning.ChallengeKey]);
        }
    }

    public static void ValidateLearning(CodingChallengeLearning learning, CatalogEntry challenge)
    {
        if (learning is null)
        {
            throw new InvalidOperationException("Coding challenge learning entry is required.");
        }

        var key = learning.ChallengeKey ?? string.Empty;
        if (challenge is null)
        {
            throw new InvalidOperationException($"Coding challenge '{key}' learning content requires a challenge entry.");
        }

        if (string.IsNullOrWhiteSpace(key) || key.Length > MaxChallengeKeyLength)
        {
            throw new InvalidOperationException($"Coding challenge '{key}' has an invalid challenge key.");
        }

        if (!string.Equals(key, challenge.Challenge.Key, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Coding challenge '{key}' learning content does not match challenge '{challenge.Challenge.Key}'.");
        }

        if (learning.Examples is null || learning.Examples.Count is < 2 or > 4)
        {
            throw Fail(key, "must declare between two and four examples.");
        }

        var entryPointPrefix = challenge.Challenge.EntryPoint + "(";
        var publicTexts = new List<string>();
        foreach (var example in learning.Examples)
        {
            if (example is null)
            {
                throw Fail(key, "examples must not be null.");
            }

            RequireText(key, "example input", example.Input, MaxInputLength);
            if (!example.Input.StartsWith(entryPointPrefix, StringComparison.Ordinal))
            {
                throw Fail(key, $"example input must start with '{entryPointPrefix}'.");
            }

            RequireText(key, "example output", example.Output, MaxOutputLength);
            ValidateOutput(key, example.Output);
            RequireText(key, "example explanation", example.Explanation, MaxExampleExplanationLength);
            publicTexts.Add(example.Input);
            publicTexts.Add(example.Output);
            publicTexts.Add(example.Explanation);
        }

        if (learning.Hints is null || learning.Hints.Count != 3)
        {
            throw Fail(key, "must declare exactly three hints.");
        }

        var seenHints = new HashSet<string>(StringComparer.Ordinal);
        foreach (var hint in learning.Hints)
        {
            RequireText(key, "hint", hint, MaxHintLength);
            if (!seenHints.Add(hint.Trim()))
            {
                throw Fail(key, "hints must be distinct.");
            }

            publicTexts.Add(hint);
        }

        RequireText(key, "explanation", learning.Explanation, MaxExplanationLength);
        RequireText(key, "time complexity", learning.TimeComplexity, MaxComplexityLength);
        RequireText(key, "space complexity", learning.SpaceComplexity, MaxComplexityLength);
        publicTexts.Add(learning.Explanation);
        publicTexts.Add(learning.TimeComplexity);
        publicTexts.Add(learning.SpaceComplexity);

        ValidatePublicCopy(key, challenge, publicTexts);
    }

    private static void ValidateOutput(string key, string output)
    {
        var trimmed = output.Trim();
        if (trimmed.StartsWith(ThrowsPrefix, StringComparison.Ordinal))
        {
            var exceptionName = trimmed[ThrowsPrefix.Length..];
            if (!AllowedExceptionNames.Contains(exceptionName))
            {
                throw Fail(key, $"example output names an unsupported exception '{exceptionName}'.");
            }

            return;
        }

        try
        {
            using var _ = JsonDocument.Parse(output);
        }
        catch (JsonException)
        {
            throw Fail(key, "example output must be valid JSON or an exact throws declaration.");
        }
    }

    private static void ValidatePublicCopy(string key, CatalogEntry challenge, IReadOnlyList<string> publicTexts)
    {
        foreach (var text in publicTexts)
        {
            foreach (var token in ForbiddenTokens)
            {
                if (text.Contains(token, StringComparison.OrdinalIgnoreCase))
                {
                    throw Fail(key, $"public learning text must not contain the reserved token '{token}'.");
                }
            }

            foreach (var testName in challenge.Harness.TestNames)
            {
                if (!string.IsNullOrWhiteSpace(testName) && text.Contains(testName, StringComparison.OrdinalIgnoreCase))
                {
                    throw Fail(key, "public learning text must not contain a hidden test name.");
                }
            }
        }

        foreach (var source in new[] { challenge.Harness.Source, challenge.Harness.ReferenceSolution })
        {
            if (string.IsNullOrWhiteSpace(source))
            {
                continue;
            }

            foreach (var line in source.Split('\n'))
            {
                var trimmed = line.Trim();
                if (trimmed.Length < MinLeakLineLength)
                {
                    continue;
                }

                foreach (var text in publicTexts)
                {
                    if (text.Contains(trimmed, StringComparison.OrdinalIgnoreCase))
                    {
                        throw Fail(key, "public learning text must not repeat hidden harness or reference solution code.");
                    }
                }
            }
        }
    }

    private static void RequireText(string key, string fieldName, string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength)
        {
            throw Fail(key, $"requires a non-blank {fieldName} of at most {maxLength} characters.");
        }
    }

    private static InvalidOperationException Fail(string challengeKey, string reason) =>
        new($"Coding challenge '{challengeKey}' {reason}");
}
