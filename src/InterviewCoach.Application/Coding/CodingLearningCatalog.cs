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

    public static IReadOnlyList<CodingChallengeLearning> Entries { get; } =
    [
        new(
            "chunk-by-size",
            [
                new("Solution.ChunkBySize(new[] { 1, 2, 3, 4 }, 2)", "[[1,2],[3,4]]", "Splits four values into two equal-sized groups."),
                new("Solution.ChunkBySize(new[] { 1, 2, 3, 4, 5 }, 2)", "[[1,2],[3,4],[5]]", "The final group holds the leftover value."),
                new("Solution.ChunkBySize(Array.Empty<int>(), 3)", "[]", "No values yields no groups."),
                new("Solution.ChunkBySize(new[] { 1, 2 }, 0)", "throws ArgumentException", "A chunk size below one throws an argument exception."),
            ],
            [
                "Walk through the values from the start and collect each slice before moving to the next position.",
                "Advance an index by the chunk size and take at most that many remaining values for each group.",
                "Validate the inputs first: null throws ArgumentNullException and a size below one throws ArgumentException; an array with no values needs no groups.",
            ],
            "Iterating in jumps of the requested size and taking at most that many remaining values produces groups in input order, with only the final group possibly shorter. The loop visits each chunk boundary once, so time is linear in the input and the result stores each value once.",
            "O(n) time",
            "O(n) space"),
        new(
            "distinct-in-order",
            [
                new("Solution.DistinctInOrder(new[] { 3, 1, 3, 2, 1 })", "[3,1,2]", "Keeps the first occurrence of each value in input order."),
                new("Solution.DistinctInOrder(Array.Empty<int>())", "[]", "No values produces an empty array."),
                new("Solution.DistinctInOrder(new[] { 4, 4, 4 })", "[4]", "Repeated copies of one value collapse to a single entry."),
                new("Solution.DistinctInOrder(null!)", "throws ArgumentNullException", "A null array is rejected with an argument null exception."),
            ],
            [
                "Scan the array from left to right and decide whether each value has already been kept.",
                "Keep a hash set for seen values and a list for the result, then return the list as an array.",
                "Handle a null array before looping, and note that an array with no elements needs no entries in the result.",
            ],
            "A single left-to-right pass with a hash set records each new value once, so first occurrences stay in their original positions. Set lookups take average constant time, so the work grows linearly with the number of values.",
            "O(n) time",
            "O(n) space"),
        new(
            "group-totals",
            [
                new("Solution.GroupTotals(new[] { 2, 1, 2, 3 }, new[] { 5, 10, 7, 2 }, 0)", "[[1,1,10],[2,2,12],[3,1,2]]", "Groups rows by key with count and total, sorted by key."),
                new("Solution.GroupTotals(new[] { 2, 1, 2, 3 }, new[] { 5, 10, 7, 2 }, 10)", "[[1,1,10],[2,2,12]]", "Keeps only groups whose total reaches the minimum."),
                new("Solution.GroupTotals(Array.Empty<int>(), Array.Empty<int>(), 0)", "[]", "No rows produce no groups."),
                new("Solution.GroupTotals(new[] { 1 }, new[] { 5, 6 }, 0)", "throws ArgumentException", "Arrays of different lengths throw an argument exception."),
            ],
            [
                "Accumulate a running count and sum for each distinct key while walking both arrays together.",
                "Use a dictionary keyed by the key value, update its count and total for each row, then filter by the minimum total, sort by key, and project the triples.",
                "Reject null arrays with ArgumentNullException and mismatched lengths with ArgumentException; keep groups whose total equals the minimum, and accumulate totals in a 64-bit integer.",
            ],
            "A dictionary builds one entry per distinct key in a single pass over the paired arrays, updating count and total together. Filtering and ordering the dictionary entries costs only as much as the number of distinct keys. Totals use a 64-bit integer so summing many amounts cannot overflow.",
            "O(n + u log u) time",
            "O(u) space"),
        new(
            "keyset-page-filter",
            [
                new("Solution.KeysetPage(new[] { 3, 1, 2 }, new[] { 10, 20, 20 }, 10, 0, 2)", "[3,1]", "Returns the first two ids after the cursor in page order."),
                new("Solution.KeysetPage(new[] { 3, 1, 2, 4 }, new[] { 10, 20, 20, 30 }, 20, 2, 5)", "[4]", "Only the row with a timestamp and id past the cursor qualifies."),
                new("Solution.KeysetPage(Array.Empty<int>(), Array.Empty<int>(), 0, 0, 2)", "[]", "No rows produce an empty page."),
                new("Solution.KeysetPage(new[] { 1 }, new[] { 10 }, 0, 0, 0)", "throws ArgumentOutOfRangeException", "A page size below one throws an out-of-range exception."),
            ],
            [
                "Compare each row's timestamp and id pair against the cursor, then order the survivors before taking a page.",
                "Keep rows where the timestamp is later, or equal with a larger id, sort by timestamp first and then by id, and take the requested count.",
                "Validate arrays first: null throws ArgumentNullException, differing lengths throw ArgumentException, and a page size below one throws ArgumentOutOfRangeException; a row equal to the cursor is not included.",
            ],
            "The filter compares each row to the cursor by timestamp and id, then sorting on timestamp followed by id keeps the keyset order stable. Taking the requested count yields at most one page. Sorting dominates, so time grows with the number of rows times the logarithm of that number.",
            "O(n log n) time",
            "O(n) space"),
        new(
            "outbox-dispatch-plan",
            [
                new("Solution.OutboxBatch(new[] { 10, 20, 30, 40 }, new[] { 0, 3, 1, 0 }, new[] { 100, 50, 80, 90 }, 100, 2, 3)", "[30,40]", "Skips the exhausted row and keeps the two earliest visible ids."),
                new("Solution.OutboxBatch(new[] { 2, 1 }, new[] { 0, 0 }, new[] { 50, 50 }, 50, 5, 1)", "[1,2]", "Ties on visibility time are broken by the smaller id."),
                new("Solution.OutboxBatch(Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>(), 0, 10, 3)", "[]", "No pending rows produces an empty result."),
                new("Solution.OutboxBatch(new[] { 1 }, new[] { 0 }, new[] { 10 }, 10, 0, 3)", "throws ArgumentOutOfRangeException", "A batch limit below one throws an out-of-range exception."),
            ],
            [
                "Decide which rows are due and still have attempts left, then choose the earliest ones up to the batch limit.",
                "Pair ids with attempts and visibility times, keep rows under the attempt cap that are visible by now, sort by visibility time and then by id, and take the batch size.",
                "Validate the arrays before filtering: null arrays throw ArgumentNullException, length mismatches throw ArgumentException, and negative time or non-positive batch or attempt limits throw ArgumentOutOfRangeException; visibility exactly at the current time counts as due.",
            ],
            "Filtering removes rows that are hidden or out of attempts, and sorting by visibility time then id makes dispatch order deterministic. Taking only the batch limit caps the work for one dispatch cycle. Sorting dominates the runtime, and the result stores at most the batch size of identifiers.",
            "O(n log n) time",
            "O(n) space"),
        new(
            "paginate-window",
            [
                new("Solution.Paginate(25, 2, 10)", "[10,10]", "The second page of ten rows skips the first ten items."),
                new("Solution.Paginate(25, 3, 10)", "[20,5]", "The final page returns only the five remaining rows."),
                new("Solution.Paginate(10, 2147483647, 100)", "[2147483647,0]", "A huge page number saturates the skip and returns no rows."),
                new("Solution.Paginate(25, 0, 10)", "throws ArgumentOutOfRangeException", "A page number below one throws an out-of-range exception."),
            ],
            [
                "Translate the one-based page number into how many rows come before it, then work out how many rows remain.",
                "Validate the inputs, compute the skip in a wider integer type, clamp the remaining count at zero, and cap the skip at the largest 32-bit integer.",
                "Watch for overflow with large page numbers, out-of-range arguments throw ArgumentOutOfRangeException, and a page starting after the data returns zero rows.",
            ],
            "The skip grows linearly with the page number, so computing it in a 64-bit integer avoids overflow before capping it at the largest integer value. The take is the requested page size bounded by the rows left after the skip and never negative. All arithmetic is constant time regardless of dataset size.",
            "O(1) time",
            "O(1) space"),
        new(
            "rate-limit-window",
            [
                new("Solution.AllowedRequests(new[] { 0, 100, 200 }, 2, 1000)", "[true,true,false]", "Two requests fit inside the window and the third is denied."),
                new("Solution.AllowedRequests(new[] { 0, 50, 90, 150, 151 }, 2, 100)", "[true,true,false,true,true]", "Earlier allowed requests leave the window so later ones pass."),
                new("Solution.AllowedRequests(new[] { 5, 1 }, 1, 100)", "throws ArgumentException", "Decreasing timestamps throw an argument exception."),
                new("Solution.AllowedRequests(new[] { 0 }, 0, 100)", "throws ArgumentOutOfRangeException", "A limit below one throws an out-of-range exception."),
            ],
            [
                "Track recent allowed timestamps in order and decide each request from what is still inside the window.",
                "Keep a queue of accepted timestamps, drop the ones at or before the current time minus the window, and accept the request only while fewer than the limit remain.",
                "Denied requests must not consume capacity, a timestamp exactly one window older frees its slot, and validate null arrays, non-positive limits or windows, and decreasing timestamps before processing.",
            ],
            "Each request enters the queue at most once and leaves it at most once, so the total work is linear in the number of timestamps. Storing only accepted timestamps in a queue makes the window boundary check constant time per request, and denied requests leave the queue untouched.",
            "O(n) time",
            "O(n) space"),
        new(
            "retry-delays",
            [
                new("Solution.RetryDelays(4, 100, 1000)", "[100,200,400,800]", "Each attempt doubles the previous delay until the cap."),
                new("Solution.RetryDelays(5, 100, 500)", "[100,200,400,500,500]", "Delays stop growing once they reach the maximum."),
                new("Solution.RetryDelays(0, 100, 1000)", "[]", "A zero attempt count yields an empty schedule."),
                new("Solution.RetryDelays(2, 500, 100)", "throws ArgumentException", "A maximum below the base delay throws an argument exception."),
            ],
            [
                "Build the schedule one entry at a time, starting from the base delay and doubling after each step.",
                "Keep a running delay, write the smaller of that delay and the cap for each position, then double it and clamp to the cap.",
                "Validate the delays first, return an empty array for zero or negative counts, and use a wider integer type so doubling cannot overflow before the cap applies.",
            ],
            "Each entry takes the smaller of the current delay and the cap, so the schedule doubles until it reaches the ceiling and then repeats that ceiling. Keeping the running value in a 64-bit integer avoids overflow when doubling large delays. Time is proportional to the number of attempts and the result stores one number per entry.",
            "O(n) time",
            "O(n) space"),
    ];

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
