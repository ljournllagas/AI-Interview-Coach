namespace InterviewCoach.Application.Coding;

public static class CodingChallengeCatalog
{
    public static IReadOnlyList<CodingChallenge> Challenges => Entries.Select(entry => entry.Challenge).ToList();

    public static IReadOnlyList<CodingChallengeView> PublicViews => Entries
        .OrderBy(entry => entry.Challenge.CareerProfileKey, StringComparer.Ordinal)
        .ThenBy(entry => entry.Challenge.Key, StringComparer.Ordinal)
        .Select(entry => new CodingChallengeView(
            entry.Challenge.Key,
            entry.Challenge.Title,
            entry.Challenge.Language,
            entry.Challenge.CareerProfileKey,
            entry.Challenge.CareerProfileDisplayName,
            entry.Challenge.Description,
            entry.Challenge.StarterCode))
        .ToList();

    public static CatalogEntry? Find(string key) =>
        Entries.FirstOrDefault(entry => entry.Challenge.Key == key);

    public static CatalogEntry Get(string key) =>
        Find(key) ?? throw new KeyNotFoundException($"Unknown coding challenge '{key}'.");

    public static void ValidateCatalog()
    {
        if (Entries.Count != 4 || Entries.Select(entry => entry.Challenge.Key).Distinct().Count() != 4)
        {
            throw new InvalidOperationException("Coding challenge catalog must contain four unique challenges.");
        }

        foreach (var entry in Entries)
        {
            if (entry.Harness.TestNames.Count != 4
                || string.IsNullOrWhiteSpace(entry.Harness.Source)
                || string.IsNullOrWhiteSpace(entry.Harness.ReferenceSolution)
                || string.IsNullOrWhiteSpace(entry.Challenge.StarterCode))
            {
                throw new InvalidOperationException($"Coding challenge '{entry.Challenge.Key}' is incomplete.");
            }
        }
    }

    private static IReadOnlyList<CatalogEntry> Build() =>
    [
        new(
            new CodingChallenge(
                "distinct-in-order",
                "Distinct values in order",
                "csharp",
                "dotnet-backend-engineer",
                ".NET Backend Engineer",
                "Implement Solution.DistinctInOrder(int[] values): return the values with duplicates removed, keeping the first occurrence order. Null must throw ArgumentNullException; empty returns an empty array.",
                "using System;\n\npublic static class Solution\n{\n    public static int[] DistinctInOrder(int[] values)\n    {\n        // TODO: remove duplicates while keeping first-seen order.\n        return values;\n    }\n}\n",
                "Solution.DistinctInOrder"),
            new CodingChallengeHarness(
                "Harness.cs",
                "Solution.DistinctInOrder",
                ["empty input", "removes duplicates in first-seen order", "keeps distinct values unchanged", "null input is rejected"],
                CSharpDistinctHarness,
                "using System;\nusing System.Collections.Generic;\npublic static class Solution\n{\n    public static int[] DistinctInOrder(int[] values)\n    {\n        if (values is null) throw new ArgumentNullException(nameof(values));\n        var seen = new HashSet<int>();\n        var result = new List<int>();\n        foreach (var value in values) if (seen.Add(value)) result.Add(value);\n        return result.ToArray();\n    }\n}\n")),
        new(
            new CodingChallenge(
                "chunk-by-size",
                "Chunk values by size",
                "csharp",
                "dotnet-backend-engineer",
                ".NET Backend Engineer",
                "Implement Solution.ChunkBySize(int[] values, int size): split values into chunks of at most size while preserving order. Size <= 0 must throw ArgumentException; null must throw ArgumentNullException; empty returns an empty list.",
                "using System;\nusing System.Collections.Generic;\n\npublic static class Solution\n{\n    public static List<List<int>> ChunkBySize(int[] values, int size)\n    {\n        // TODO: split values into chunks.\n        return new List<List<int>>();\n    }\n}\n",
                "Solution.ChunkBySize"),
            new CodingChallengeHarness(
                "Harness.cs",
                "Solution.ChunkBySize",
                ["empty input", "chunks preserve order and size", "last chunk can be smaller", "invalid size is rejected"],
                CSharpChunkHarness,
                "using System;\nusing System.Collections.Generic;\nusing System.Linq;\npublic static class Solution\n{\n    public static List<List<int>> ChunkBySize(int[] values, int size)\n    {\n        if (values is null) throw new ArgumentNullException(nameof(values));\n        if (size <= 0) throw new ArgumentException(\"size must be positive.\", nameof(size));\n        var result = new List<List<int>>();\n        for (var index = 0; index < values.Length; index += size)\n            result.Add(values.Skip(index).Take(size).ToList());\n        return result;\n    }\n}\n")),
        new(
            new CodingChallenge(
                "top-k-tokens",
                "Top K tokens",
                "python",
                "ai-engineer",
                "AI Engineer",
                "Implement top_k_tokens(text, k): lowercase the text, extract ASCII alphanumeric tokens, and return the k most frequent tokens sorted by count descending then token ascending. Empty input or k <= 0 returns an empty list.",
                "def top_k_tokens(text, k):\n    \"\"\"Return the k most frequent lowercase ASCII alphanumeric tokens.\"\"\"\n    # TODO: count tokens and order them.\n    return []\n",
                "top_k_tokens"),
            new CodingChallengeHarness(
                "harness.py",
                "top_k_tokens",
                ["empty input", "orders by count then token", "respects k", "handles punctuation and case"],
                PythonTopTokensHarness,
                "import re\nfrom collections import Counter\n\ndef top_k_tokens(text, k):\n    if k <= 0 or not text:\n        return []\n    counts = Counter(re.findall(r'[a-z0-9]+', text.lower()))\n    ordered = sorted(counts.items(), key=lambda item: (-item[1], item[0]))\n    return [token for token, _ in ordered[:k]]\n")),
        new(
            new CodingChallenge(
                "merge-intervals",
                "Merge intervals",
                "python",
                "ai-engineer",
                "AI Engineer",
                "Implement merge_intervals(intervals): given (start, end) tuples, merge overlapping or touching intervals and return sorted merged tuples. Empty input returns an empty list.",
                "def merge_intervals(intervals):\n    \"\"\"Merge overlapping or touching (start, end) intervals.\"\"\"\n    # TODO: sort and merge intervals.\n    return []\n",
                "merge_intervals"),
            new CodingChallengeHarness(
                "harness.py",
                "merge_intervals",
                ["empty input", "merges overlapping intervals", "merges touching intervals", "handles unsorted input"],
                PythonMergeIntervalsHarness,
                "def merge_intervals(intervals):\n    if not intervals:\n        return []\n    ordered = sorted(intervals)\n    merged = [list(ordered[0])]\n    for start, end in ordered[1:]:\n        if start <= merged[-1][1]:\n            merged[-1][1] = max(merged[-1][1], end)\n        else:\n            merged.append([start, end])\n    return [tuple(item) for item in merged]\n")),
    ];

    private const string CSharpHarnessPrelude = """
        using System;
        using System.Collections.Generic;
        using System.IO;
        using System.Linq;
        using System.Text.Json;

        public static class Harness
        {
            private sealed record TestResult(string Name, bool Passed, string Message);

            public static int Main(string[] args)
            {
                var results = new List<TestResult>();
                void Run(string name, Func<bool> test)
                {
                    var passed = false;
                    try { passed = test(); }
                    catch { passed = false; }
                    results.Add(new TestResult(name, passed, passed ? string.Empty : "Output did not match expected behavior."));
                }
        """;

    private const string CSharpHarnessEpilogue = """
                var json = JsonSerializer.Serialize(new { nonce = args[0], expected = results.Count, tests = results }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
                File.WriteAllText(args[1], json);
                return results.All(item => item.Passed) ? 0 : 1;
            }
        }
        """;

    private static readonly string CSharpDistinctHarness = CSharpHarnessPrelude + """

                Run("empty input", () => Solution.DistinctInOrder(Array.Empty<int>()).SequenceEqual(Array.Empty<int>()));
                Run("removes duplicates in first-seen order", () => Solution.DistinctInOrder(new[] { 3, 1, 3, 2, 1 }).SequenceEqual(new[] { 3, 1, 2 }));
                Run("keeps distinct values unchanged", () => Solution.DistinctInOrder(new[] { 4, 5, 6 }).SequenceEqual(new[] { 4, 5, 6 }));
                Run("null input is rejected", () => { try { Solution.DistinctInOrder(null!); return false; } catch (ArgumentNullException) { return true; } catch { return false; } });
        """ + "\n" + CSharpHarnessEpilogue;

    private static readonly string CSharpChunkHarness = CSharpHarnessPrelude + """
                static bool SameChunks(List<List<int>> actual, params int[][] expected)
                {
                    if (actual is null || actual.Count != expected.Length) return false;
                    for (var i = 0; i < expected.Length; i++)
                        if (!actual[i].SequenceEqual(expected[i])) return false;
                    return true;
                }

                Run("empty input", () => { var result = Solution.ChunkBySize(Array.Empty<int>(), 2); return result is not null && result.Count == 0; });
                Run("chunks preserve order and size", () => SameChunks(Solution.ChunkBySize(new[] { 1, 2, 3, 4 }, 2), new[] { 1, 2 }, new[] { 3, 4 }));
                Run("last chunk can be smaller", () => SameChunks(Solution.ChunkBySize(new[] { 1, 2, 3, 4, 5 }, 2), new[] { 1, 2 }, new[] { 3, 4 }, new[] { 5 }));
                Run("invalid size is rejected", () => { var badSize = false; try { Solution.ChunkBySize(new[] { 1 }, 0); } catch (ArgumentException) { badSize = true; } catch { badSize = false; } var badNull = false; try { Solution.ChunkBySize(null!, 2); } catch (ArgumentNullException) { badNull = true; } catch { badNull = false; } return badSize && badNull; });
        """ + "\n" + CSharpHarnessEpilogue;

    private const string PythonHarnessFooter = """
        import json
        import sys

        tests = []

        def run(name, test):
            try:
                passed = bool(test())
            except Exception:
                passed = False
            tests.append({"name": name, "passed": passed, "message": "" if passed else "Output did not match expected behavior."})

        """;

    private const string PythonHarnessEnd = """
        payload = {"nonce": sys.argv[1], "expected": len(tests), "tests": tests}
        with open(sys.argv[2], "w", encoding="utf-8") as handle:
            json.dump(payload, handle)
        sys.exit(0 if all(item["passed"] for item in tests) else 1)
        """;

    private static readonly string PythonTopTokensHarness = PythonHarnessFooter + """
        from solution import top_k_tokens

        run("empty input", lambda: top_k_tokens("", 3) == [])
        run("orders by count then token", lambda: top_k_tokens("b a b c a b", 2) == ["b", "a"])
        run("respects k", lambda: top_k_tokens("one two three", 2) == ["one", "three"])
        run("handles punctuation and case", lambda: top_k_tokens("AI, ai! ML ml ml", 2) == ["ml", "ai"] and top_k_tokens("one two", 0) == [] and top_k_tokens("a b", -1) == [] and top_k_tokens("b a", 5) == ["a", "b"])
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonMergeIntervalsHarness = PythonHarnessFooter + """
        from solution import merge_intervals

        run("empty input", lambda: merge_intervals([]) == [])
        run("merges overlapping intervals", lambda: merge_intervals([(1, 4), (2, 5), (7, 9)]) == [(1, 5), (7, 9)])
        run("merges touching intervals", lambda: merge_intervals([(1, 2), (2, 3)]) == [(1, 3)])
        run("handles unsorted input", lambda: merge_intervals([(5, 7), (1, 3), (2, 2)]) == [(1, 3), (5, 7)])
        """ + "\n" + PythonHarnessEnd;

    private static readonly IReadOnlyList<CatalogEntry> Entries = Build();
}

public sealed record CatalogEntry(CodingChallenge Challenge, CodingChallengeHarness Harness);
