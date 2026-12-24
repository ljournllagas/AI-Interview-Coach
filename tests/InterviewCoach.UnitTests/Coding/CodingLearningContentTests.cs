using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using InterviewCoach.Application.Coding;
using InterviewCoach.Infrastructure.Coding;
using Microsoft.Extensions.Options;

namespace InterviewCoach.UnitTests.Coding;

public sealed class CodingLearningContentTests
{
    private const string CSharpKey = "distinct-in-order";
    private const string PythonKey = "top-k-tokens";

    private const string CSharpPrelude = """
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Globalization;
        using System.IO;
        using System.Linq;
        using System.Runtime.CompilerServices;
        using System.Text.Json;

        public static class Harness
        {
            private sealed record TestResult(string Name, bool Passed, string Message);

            private static string ToJson(object? value)
            {
                if (value is null) return "null";
                if (value is bool flag) return flag ? "true" : "false";
                if (value is string text) return JsonSerializer.Serialize(text);
                if (value is char character) return JsonSerializer.Serialize(character.ToString());
                if (value is ITuple tuple)
                {
                    var parts = new List<string>();
                    for (var index = 0; index < tuple.Length; index++) parts.Add(ToJson(tuple[index]));
                    return "[" + string.Join(",", parts) + "]";
                }
                if (value is IEnumerable sequence)
                {
                    var parts = new List<string>();
                    foreach (var item in sequence) parts.Add(ToJson(item));
                    return "[" + string.Join(",", parts) + "]";
                }
                if (value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal)
                    return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "null";
                return JsonSerializer.Serialize(value.ToString());
            }

            private static bool JsonMatches(JsonElement expected, JsonElement actual)
            {
                if (expected.ValueKind != actual.ValueKind) return false;
                switch (expected.ValueKind)
                {
                    case JsonValueKind.Null:
                    case JsonValueKind.True:
                    case JsonValueKind.False:
                        return true;
                    case JsonValueKind.Number:
                        return Math.Abs(expected.GetDouble() - actual.GetDouble()) <= 1e-9;
                    case JsonValueKind.String:
                        return string.Equals(expected.GetString(), actual.GetString(), StringComparison.Ordinal);
                    case JsonValueKind.Array:
                        var expectedItems = expected.EnumerateArray().ToList();
                        var actualItems = actual.EnumerateArray().ToList();
                        return expectedItems.Count == actualItems.Count
                            && expectedItems.Zip(actualItems).All(pair => JsonMatches(pair.First, pair.Second));
                    case JsonValueKind.Object:
                        var expectedProperties = expected.EnumerateObject().ToDictionary(property => property.Name, property => property.Value, StringComparer.Ordinal);
                        var actualProperties = actual.EnumerateObject().ToDictionary(property => property.Name, property => property.Value, StringComparer.Ordinal);
                        return expectedProperties.Count == actualProperties.Count
                            && expectedProperties.All(pair => actualProperties.TryGetValue(pair.Key, out var actualValue) && JsonMatches(pair.Value, actualValue));
                    default:
                        return false;
                }
            }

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

    private const string CSharpEpilogue = """
                var json = JsonSerializer.Serialize(new { nonce = args[0], expected = results.Count, tests = results }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
                File.WriteAllText(args[1], json);
                return results.All(item => item.Passed) ? 0 : 1;
            }
        }
        """;

    private const string PythonPrelude = """
        import json
        import math
        import sys

        from solution import {FUNCTION}

        def _normalize(value):
            if value is None or isinstance(value, (bool, int, float, str)):
                return value
            if isinstance(value, (list, tuple)):
                return [_normalize(item) for item in value]
            if isinstance(value, dict):
                return {str(key): _normalize(item) for key, item in value.items()}
            return value

        def _matches(expected, actual):
            if isinstance(expected, bool) or isinstance(actual, bool):
                return type(expected) is type(actual) and expected == actual
            if isinstance(expected, (int, float)) and isinstance(actual, (int, float)):
                return math.fabs(expected - actual) <= 1e-9
            if isinstance(expected, str) or isinstance(actual, str):
                return type(expected) is type(actual) and expected == actual
            if isinstance(expected, list) and isinstance(actual, list):
                return len(expected) == len(actual) and all(_matches(left, right) for left, right in zip(expected, actual))
            if isinstance(expected, dict) and isinstance(actual, dict):
                return expected.keys() == actual.keys() and all(_matches(expected[key], actual[key]) for key in expected)
            return expected is None and actual is None

        def _raises_exact(action, name):
            try:
                action()
                return False
            except Exception as error:
                return type(error).__name__ == name

        tests = []

        def run(name, test):
            try:
                passed = bool(test())
            except Exception:
                passed = False
            tests.append({"name": name, "passed": passed, "message": "" if passed else "Output did not match expected behavior."})
        """;

    private const string PythonEnd = """
        payload = {"nonce": sys.argv[1], "expected": len(tests), "tests": tests}
        with open(sys.argv[2], "w", encoding="utf-8") as handle:
            json.dump(payload, handle)
        sys.exit(0 if all(item["passed"] for item in tests) else 1)
        """;

    private static ProcessCodeExecutionRunner Runner() => new(Options.Create(new CodingRunnerOptions
    {
        DotnetExecutable = "dotnet",
        PythonExecutable = OperatingSystem.IsWindows() ? "python" : "python3",
        TimeoutSeconds = 60,
    }));

    private static CodingChallengeLearning ValidCSharpLearning() => new(
        CSharpKey,
        [
            new("Solution.DistinctInOrder(new[] { 3, 1, 3, 2, 1 })", "[3, 1, 2]", "Keeps the first occurrence of each value."),
            new("Solution.DistinctInOrder(Array.Empty<int>())", "[]", "No values produces an empty array."),
        ],
        [
            "Scan left to right and remember which values you have already kept.",
            "Keep a set of seen values and a list of results, then return the list as an array.",
            "Reject null values with an argument exception and keep first-seen order.",
        ],
        "A hash set records each new value once in a single pass, preserving the first-seen order without reordering the input.",
        "O(n) time",
        "O(n) space");

    private static CodingChallengeLearning ValidPythonLearning() => new(
        PythonKey,
        [
            new("top_k_tokens(\"b a b c a b\", 2)", "[\"b\",\"a\"]", "Counts each lowercased word and returns the top tokens."),
            new("top_k_tokens(\"\", 3)", "[]", "An empty text returns an empty list."),
        ],
        [
            "Split the text into words and count how often each word appears.",
            "Lowercase each word, order tokens by count descending then alphabetically, and take the first k.",
            "Handle blank text and non-positive k as an empty list, and ignore punctuation around words.",
        ],
        "A frequency map counts words in one pass and sorting the entries by count then token produces the deterministic top-k list.",
        "O(n + u log u) time",
        "O(u) space");

    private static string Literal(string value) => JsonSerializer.Serialize(value);

    private static string BuildCSharpHarness(IReadOnlyList<CodingExample> examples)
    {
        var tests = new StringBuilder();
        for (var index = 0; index < examples.Count; index++)
        {
            var example = examples[index];
            var name = Literal($"Example {index + 1}");
            var output = example.Output.Trim();
            if (output.StartsWith("throws ", StringComparison.Ordinal))
            {
                var exceptionName = output["throws ".Length..];
                tests.Append($"                Run({name}, () => {{ try {{ {example.Input}; return false; }} catch (Exception error) {{ return error.GetType() == typeof({exceptionName}); }} }});\n");
            }
            else
            {
                tests.Append($"                Run({name}, () => {{ using var actual = JsonDocument.Parse(ToJson({example.Input})); using var expected = JsonDocument.Parse({Literal(output)}); return JsonMatches(expected.RootElement, actual.RootElement); }});\n");
            }
        }

        return CSharpPrelude + "\n" + tests + CSharpEpilogue;
    }

    private static string BuildPythonHarness(string functionName, IReadOnlyList<CodingExample> examples)
    {
        var tests = new StringBuilder();
        for (var index = 0; index < examples.Count; index++)
        {
            var example = examples[index];
            var name = Literal($"Example {index + 1}");
            var output = example.Output.Trim();
            if (output.StartsWith("throws ", StringComparison.Ordinal))
            {
                var exceptionName = output["throws ".Length..];
                tests.Append($"run({name}, lambda: _raises_exact(lambda: {example.Input}, {Literal(exceptionName)}))\n");
            }
            else
            {
                tests.Append($"run({name}, lambda: _matches(json.loads({Literal(output)}), _normalize({example.Input})))\n");
            }
        }

        return PythonPrelude.Replace("{FUNCTION}", functionName) + "\n" + tests + PythonEnd;
    }

    private static (string Source, IReadOnlyList<string> TestNames) BuildExampleHarness(
        CatalogEntry entry,
        IReadOnlyList<CodingExample> examples)
    {
        var testNames = examples.Select((_, index) => $"Example {index + 1}").ToArray();
        var source = entry.Challenge.Language == "csharp"
            ? BuildCSharpHarness(examples)
            : BuildPythonHarness(entry.Challenge.EntryPoint, examples);
        return (source, testNames);
    }

    private static async Task<CodeExecutionResult> RunExamplesAsync(
        CatalogEntry entry,
        IReadOnlyList<CodingExample> examples,
        string code)
    {
        var (source, testNames) = BuildExampleHarness(entry, examples);
        var runner = Runner();
        return await runner.RunHarnessForTestAsync(
            entry,
            source,
            testNames,
            code,
            TestContext.Current.CancellationToken);
    }

    private static void AssertLearningRejected(
        CodingChallengeLearning learning,
        CatalogEntry entry,
        string? messageContains = null)
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => CodingLearningCatalog.ValidateLearning(learning, entry));
        if (messageContains is not null)
        {
            Assert.Contains(messageContains, exception.Message);
        }
    }

    [Fact]
    public void ValidateLearning_accepts_valid_entries_and_whitespace_json_output()
    {
        var csharp = CodingChallengeCatalog.Get(CSharpKey);
        var python = CodingChallengeCatalog.Get(PythonKey);

        CodingLearningCatalog.ValidateLearning(ValidCSharpLearning(), csharp);
        CodingLearningCatalog.ValidateLearning(ValidPythonLearning(), python);

        var spaced = ValidCSharpLearning() with
        {
            Examples = [new("Solution.DistinctInOrder(new[] { 2, 1, 2 })", "[ 2 , 1 ]", "Keeps first occurrences."), ValidCSharpLearning().Examples[1]],
        };
        CodingLearningCatalog.ValidateLearning(spaced, csharp);
    }

    [Fact]
    public void ValidateLearning_rejects_invalid_example_counts()
    {
        var entry = CodingChallengeCatalog.Get(CSharpKey);
        var valid = ValidCSharpLearning();

        Assert.Throws<InvalidOperationException>(() => CodingLearningCatalog.ValidateLearning(valid with { Examples = null! }, entry));
        AssertLearningRejected(valid with { Examples = [valid.Examples[0]] }, entry, CSharpKey);
        AssertLearningRejected(valid with { Examples = Enumerable.Repeat(valid.Examples[0], 5).ToList() }, entry, CSharpKey);
    }

    [Fact]
    public void ValidateLearning_rejects_blank_oversized_or_mismatched_challenge_keys()
    {
        var entry = CodingChallengeCatalog.Get(CSharpKey);
        var valid = ValidCSharpLearning();

        AssertLearningRejected(valid with { ChallengeKey = " " }, entry);
        AssertLearningRejected(valid with { ChallengeKey = new string('a', 121) }, entry);
        AssertLearningRejected(valid with { ChallengeKey = "chunk-by-size" }, entry, "chunk-by-size");
        AssertLearningRejected(valid with { ChallengeKey = "Distinct-In-Order" }, entry, "Distinct-In-Order");
    }

    [Theory]
    [InlineData("Solution.DistinctInOrderX(new[] { 1 })")]
    [InlineData("DistinctInOrder(new[] { 1 })")]
    [InlineData("new[] { 1 }")]
    public void ValidateLearning_rejects_wrong_csharp_entry_point_prefix(string input)
    {
        var entry = CodingChallengeCatalog.Get(CSharpKey);
        var valid = ValidCSharpLearning();

        AssertLearningRejected(
            valid with { Examples = [valid.Examples[0] with { Input = input }, valid.Examples[1]] },
            entry,
            CSharpKey);
    }

    [Fact]
    public void ValidateLearning_rejects_wrong_python_entry_point_prefix()
    {
        var entry = CodingChallengeCatalog.Get(PythonKey);
        var valid = ValidPythonLearning();

        AssertLearningRejected(
            valid with { Examples = [valid.Examples[0] with { Input = "top_k_tokensX(\"a\", 1)" }, valid.Examples[1]] },
            entry,
            PythonKey);
        AssertLearningRejected(
            valid with { Examples = [valid.Examples[0] with { Input = "TOP_K_TOKENS(\"a\", 1)" }, valid.Examples[1]] },
            entry,
            PythonKey);
    }

    [Fact]
    public void ValidateLearning_rejects_blank_and_oversized_fields()
    {
        var entry = CodingChallengeCatalog.Get(CSharpKey);
        var valid = ValidCSharpLearning();

        AssertLearningRejected(
            valid with { Examples = [valid.Examples[0] with { Input = " " }, valid.Examples[1]] },
            entry,
            CSharpKey);
        AssertLearningRejected(
            valid with { Examples = [valid.Examples[0] with { Input = "Solution.DistinctInOrder(" + new string('1', 300) + ")" }, valid.Examples[1]] },
            entry,
            CSharpKey);
        AssertLearningRejected(
            valid with { Examples = [valid.Examples[0] with { Output = " " }, valid.Examples[1]] },
            entry,
            CSharpKey);
        AssertLearningRejected(
            valid with { Examples = [valid.Examples[0] with { Output = "\"" + new string('a', 300) + "\"" }, valid.Examples[1]] },
            entry,
            CSharpKey);
        AssertLearningRejected(
            valid with { Examples = [valid.Examples[0] with { Explanation = " " }, valid.Examples[1]] },
            entry,
            CSharpKey);
        AssertLearningRejected(
            valid with { Examples = [valid.Examples[0] with { Explanation = new string('a', 401) }, valid.Examples[1]] },
            entry,
            CSharpKey);
        AssertLearningRejected(
            valid with { Hints = [" ", valid.Hints[1], valid.Hints[2]] },
            entry,
            CSharpKey);
        AssertLearningRejected(
            valid with { Hints = [new string('a', 401), valid.Hints[1], valid.Hints[2]] },
            entry,
            CSharpKey);
        AssertLearningRejected(valid with { Explanation = " " }, entry, CSharpKey);
        AssertLearningRejected(valid with { Explanation = new string('a', 1201) }, entry, CSharpKey);
        AssertLearningRejected(valid with { TimeComplexity = " " }, entry, CSharpKey);
        AssertLearningRejected(valid with { TimeComplexity = new string('a', 81) }, entry, CSharpKey);
        AssertLearningRejected(valid with { SpaceComplexity = " " }, entry, CSharpKey);
        AssertLearningRejected(valid with { SpaceComplexity = new string('a', 81) }, entry, CSharpKey);
    }

    [Theory]
    [InlineData("[1,")]
    [InlineData("3,1,2")]
    [InlineData("throws")]
    [InlineData("throws Exception")]
    [InlineData("throws TimeoutError")]
    [InlineData("throws argumentexception")]
    [InlineData("throws ArgumentException extra")]
    public void ValidateLearning_rejects_malformed_json_and_unknown_throws_outputs(string output)
    {
        var entry = CodingChallengeCatalog.Get(CSharpKey);
        var valid = ValidCSharpLearning();

        AssertLearningRejected(
            valid with { Examples = [valid.Examples[0] with { Output = output }, valid.Examples[1]] },
            entry,
            CSharpKey);
    }

    [Fact]
    public void ValidateLearning_rejects_wrong_hint_counts_and_duplicate_hints()
    {
        var entry = CodingChallengeCatalog.Get(CSharpKey);
        var valid = ValidCSharpLearning();

        AssertLearningRejected(valid with { Hints = [valid.Hints[0], valid.Hints[1]] }, entry, CSharpKey);
        AssertLearningRejected(valid with { Hints = [valid.Hints[0], valid.Hints[1], valid.Hints[2], "A fourth distinct hint."] }, entry, CSharpKey);
        AssertLearningRejected(valid with { Hints = [valid.Hints[0], valid.Hints[0], valid.Hints[2]] }, entry, CSharpKey);
        AssertLearningRejected(valid with { Hints = [valid.Hints[0], "  " + valid.Hints[0] + " ", valid.Hints[2]] }, entry, CSharpKey);
    }

    [Fact]
    public void ValidateLearning_rejects_hidden_harness_and_reference_solution_lines()
    {
        var entry = CodingChallengeCatalog.Get(CSharpKey);
        var valid = ValidCSharpLearning();
        var sourceLine = entry.Harness.Source.Split('\n')
            .Select(line => line.Trim())
            .First(line => line.Length >= 24 && line.Length <= 300);
        var referenceLine = entry.Harness.ReferenceSolution.Split('\n')
            .Select(line => line.Trim())
            .First(line => line.Length >= 24 && line.Length <= 300);

        AssertLearningRejected(
            valid with { Hints = [valid.Hints[0], valid.Hints[1], "Watch for " + sourceLine.ToUpperInvariant()] },
            entry,
            CSharpKey);
        AssertLearningRejected(
            valid with { Explanation = "Try to match " + referenceLine.ToLowerInvariant() + " exactly." },
            entry,
            CSharpKey);
    }

    [Fact]
    public void ValidateLearning_rejects_hidden_test_names_and_reserved_tokens()
    {
        var entry = CodingChallengeCatalog.Get(CSharpKey);
        var valid = ValidCSharpLearning();
        var testName = entry.Harness.TestNames[0];

        AssertLearningRejected(
            valid with { Hints = [valid.Hints[0], valid.Hints[1], "Watch the " + testName.ToUpperInvariant() + " case."] },
            entry,
            CSharpKey);

        foreach (var token in new[] { "harness", "referenceSolution", "entryPoint" })
        {
            AssertLearningRejected(
                valid with { Hints = [valid.Hints[0], valid.Hints[1], "Never expose the " + token.ToUpperInvariant() + " here."] },
                entry,
                CSharpKey);
            AssertLearningRejected(
                valid with { Examples = [valid.Examples[0] with { Explanation = "Mentions " + token + "." }, valid.Examples[1]] },
                entry,
                CSharpKey);
        }
    }

    [Fact]
    public void Normalize_returns_compact_json_and_keeps_throws_outputs()
    {
        var learning = ValidCSharpLearning() with
        {
            Examples =
            [
                new("Solution.DistinctInOrder(new[] { 3, 1, 3, 2, 1 })", "[3, 1, 2]", "Keeps the first occurrence of each value."),
                new("Solution.DistinctInOrder(null!)", "throws ArgumentException", "Rejects a null array."),
            ],
        };

        var normalized = CodingLearningCatalog.Normalize(learning);

        Assert.Equal("[3,1,2]", normalized.Examples[0].Output);
        Assert.Equal("throws ArgumentException", normalized.Examples[1].Output);
        CodingLearningCatalog.ValidateLearning(normalized, CodingChallengeCatalog.Get(CSharpKey));

        var python = ValidPythonLearning() with
        {
            Examples =
            [
                new("top_k_tokens(\"b a b c a b\", 2)", "[ \"b\" , \"a\" ]", "Counts words."),
                new("top_k_tokens(\"\", 3)", "[ ]", "No words."),
            ],
        };
        var normalizedPython = CodingLearningCatalog.Normalize(python);
        Assert.Equal("[\"b\",\"a\"]", normalizedPython.Examples[0].Output);
        Assert.Equal("[]", normalizedPython.Examples[1].Output);

        Assert.Throws<InvalidOperationException>(() =>
            CodingLearningCatalog.Normalize(ValidCSharpLearning() with
            {
                Examples = [ValidCSharpLearning().Examples[0] with { Output = "[1," }, ValidCSharpLearning().Examples[1]],
            }));
    }

    [Fact]
    public void ValidateCatalog_rejects_missing_duplicate_extra_and_out_of_order_learnings()
    {
        var csharp = CodingChallengeCatalog.Get(CSharpKey);
        var python = CodingChallengeCatalog.Get(PythonKey);
        var challenges = new[] { csharp, python };
        var csharpLearning = ValidCSharpLearning();
        var pythonLearning = ValidPythonLearning();

        CodingLearningCatalog.ValidateCatalog([csharpLearning, pythonLearning], challenges);
        CodingLearningCatalog.ValidateCatalog([csharpLearning], [csharp]);

        var missing = Assert.Throws<InvalidOperationException>(
            () => CodingLearningCatalog.ValidateCatalog([csharpLearning], challenges));
        Assert.Contains(PythonKey, missing.Message);

        var duplicate = Assert.Throws<InvalidOperationException>(
            () => CodingLearningCatalog.ValidateCatalog([csharpLearning, pythonLearning, pythonLearning], challenges));
        Assert.Contains(PythonKey, duplicate.Message);

        var extra = Assert.Throws<InvalidOperationException>(
            () => CodingLearningCatalog.ValidateCatalog([csharpLearning, pythonLearning, pythonLearning with { ChallengeKey = "zzz" }], challenges));
        Assert.Contains("zzz", extra.Message);

        var outOfOrder = Assert.Throws<InvalidOperationException>(
            () => CodingLearningCatalog.ValidateCatalog([pythonLearning, csharpLearning], challenges));
        Assert.Contains(CSharpKey, outOfOrder.Message);

        var blank = Assert.Throws<InvalidOperationException>(
            () => CodingLearningCatalog.ValidateCatalog([csharpLearning with { ChallengeKey = " " }], [csharp]));
        Assert.Contains("non-blank", blank.Message);

        var invalid = Assert.Throws<InvalidOperationException>(
            () => CodingLearningCatalog.ValidateCatalog([csharpLearning with { Hints = [csharpLearning.Hints[0]] }, pythonLearning], challenges));
        Assert.Contains(CSharpKey, invalid.Message);
    }

    [Theory]
    [InlineData("distinct-in-order")]
    [InlineData("chunk-by-size")]
    [InlineData("paginate-window")]
    [InlineData("retry-delays")]
    [InlineData("group-totals")]
    [InlineData("rate-limit-window")]
    [InlineData("keyset-page-filter")]
    [InlineData("outbox-dispatch-plan")]
    [InlineData("idempotency-key-replay")]
    [InlineData("cosine-similarity")]
    [InlineData("eval-pass-at-k")]
    [InlineData("merge-intervals")]
    [InlineData("reciprocal-rank-fusion")]
    [InlineData("text-chunk-overlap")]
    [InlineData("token-f1")]
    [InlineData("tool-loop-budget")]
    [InlineData("top-k-tokens")]
    [InlineData("allocate-cost")]
    [InlineData("plan-failover-cutover")]
    [InlineData("select-standby-region")]
    [InlineData("untagged-resources")]
    [InlineData("partition-late-events")]
    [InlineData("schema-drift-fields")]
    [InlineData("streaming-window-totals")]
    [InlineData("upsert-latest-rows")]
    [InlineData("normalize-features")]
    [InlineData("probability-log-loss")]
    [InlineData("prune-stale-versions")]
    [InlineData("reliability-calibration-error")]
    [InlineData("error-budget-minutes")]
    [InlineData("rollout-canary-decision")]
    [InlineData("slo-window-burn")]
    [InlineData("merged-downtime-minutes")]
    [InlineData("redact-query-secrets")]
    [InlineData("required-scope-gaps")]
    [InlineData("rotate-due-keys")]
    [InlineData("verify-audit-chain")]
    [InlineData("rate-core-web-vitals")]
    [InlineData("wcag-contrast-ratio")]
    [InlineData("describe-tagged-event")]
    [InlineData("stale-response-filter")]
    [InlineData("evaluate-if-none-match")]
    [InlineData("funnel-event-counts")]
    [InlineData("parse-sse-events")]
    [InlineData("merge-offline-edits")]
    [InlineData("poisson-pmf")]
    [InlineData("missingness-summary")]
    [InlineData("sample-ratio-pvalue")]
    [InlineData("guardrail-launch-decision")]
    [InlineData("past-only-group-mean")]
    [InlineData("cohen-kappa-agreement")]
    [InlineData("shapley-attributions")]
    [InlineData("item-based-recommendations")]
    [InlineData("canonical-field-names")]
    [InlineData("agent-allowed-path")]
    [InlineData("oidc-claim-checks")]
    [InlineData("wilson-lower-bound")]
    [InlineData("workflow-efficiency")]
    [InlineData("trace-error-origin")]
    [InlineData("mmr-selection")]
    [InlineData("critical-path")]
    [InlineData("cidr-overlap-pairs")]
    [InlineData("w3c-traceparent-parse")]
    [InlineData("inbound-rule-match")]
    [InlineData("ai-failover-capacity")]
    [InlineData("scd2-lookup")]
    [InlineData("consumer-lag")]
    [InlineData("execution-waves")]
    [InlineData("point-in-time-features")]
    [InlineData("temperature-softmax")]
    [InlineData("trim-chat-history")]
    [InlineData("schedule-gpu-jobs")]
    [InlineData("continuous-batch-plan")]
    [InlineData("deployment-rollout-limits")]
    [InlineData("circuit-breaker-events")]
    [InlineData("route-table-lookup")]
    [InlineData("network-policy-allows")]
    [InlineData("s3-public-exposure")]
    [InlineData("semver-advisory-range")]
    [InlineData("restricted-pod-controls")]
    [InlineData("cvss-base-score")]
    public async Task Shipped_entries_for_profile_pass_examples_and_validation(string key)
    {
        var entry = CodingChallengeCatalog.Get(key);
        var learning = CodingLearningCatalog.Get(key);

        CodingLearningCatalog.ValidateLearning(learning, entry);

        var result = await RunExamplesAsync(entry, learning.Examples, entry.Harness.ReferenceSolution);

        Assert.Equal(CodeExecutionStatus.Passed, result.Status);
        Assert.Equal(learning.Examples.Count, result.TotalTests);
        Assert.Equal(learning.Examples.Count, result.PassedTests);
        Assert.All(result.Tests, test => Assert.True(test.Passed));
        Assert.All(result.Tests, test => Assert.Equal(string.Empty, test.Message));
    }

    [Fact]
    public void Catalog_covers_all_challenges_with_compact_learning_content_and_leak_free_views()
    {
        CodingChallengeCatalog.ValidateCatalog();
        Assert.Equal(81, CodingLearningCatalog.Entries.Count);
        Assert.Equal(
            CodingChallengeCatalog.Challenges.Select(challenge => challenge.Key).OrderBy(key => key, StringComparer.Ordinal).ToArray(),
            CodingLearningCatalog.Entries.Select(learning => learning.ChallengeKey).ToArray());
        Assert.Equal(
            CodingChallengeCatalog.Challenges.Select(challenge => challenge.Key).OrderBy(key => key, StringComparer.Ordinal).Distinct(StringComparer.Ordinal).Count(),
            CodingLearningCatalog.Entries.Count);

        var views = CodingChallengeCatalog.PublicViews;
        Assert.Equal(81, views.Count);
        var compactOptions = new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        foreach (var view in views)
        {
            var entry = CodingChallengeCatalog.Get(view.Key);
            var learning = CodingLearningCatalog.Get(view.Key);
            CodingLearningCatalog.ValidateLearning(learning, entry);
            Assert.NotEmpty(view.Examples);
            Assert.Equal(3, view.Hints.Count);
            Assert.Equal(learning.Examples.Select(example => example.Output), view.Examples.Select(example => example.Output));
            Assert.Equal(learning.Hints, view.Hints);

            foreach (var example in view.Examples)
            {
                if (example.Output.StartsWith("throws ", StringComparison.Ordinal))
                {
                    continue;
                }

                using var document = JsonDocument.Parse(example.Output);
                Assert.Equal(JsonSerializer.Serialize(document.RootElement, compactOptions), example.Output);
            }

            var publicTexts = view.Examples
                .SelectMany(example => new[] { example.Input, example.Output, example.Explanation })
                .Concat(view.Hints)
                .Concat([learning.Explanation, learning.TimeComplexity, learning.SpaceComplexity])
                .ToList();
            var hiddenLines = entry.Harness.Source.Split('\n')
                .Select(line => line.Trim())
                .Where(line => line.Length >= 24)
                .ToList();
            foreach (var text in publicTexts)
            {
                foreach (var token in new[] { "harness", "referenceSolution", "entryPoint" })
                {
                    Assert.DoesNotContain(token, text, StringComparison.OrdinalIgnoreCase);
                }

                foreach (var testName in entry.Harness.TestNames)
                {
                    Assert.DoesNotContain(testName, text, StringComparison.OrdinalIgnoreCase);
                }

                foreach (var hiddenLine in hiddenLines)
                {
                    Assert.DoesNotContain(hiddenLine, text, StringComparison.OrdinalIgnoreCase);
                }
            }
        }

        var json = JsonSerializer.Serialize(views, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        foreach (var token in new[] { "referenceSolution", "harness", "entryPoint" })
        {
            Assert.DoesNotContain(token, json, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Entries_are_strictly_ordered_by_challenge_key()
    {
        var entries = CodingLearningCatalog.Entries;
        for (var index = 1; index < entries.Count; index++)
        {
            Assert.True(
                string.CompareOrdinal(entries[index - 1].ChallengeKey, entries[index].ChallengeKey) < 0,
                $"{entries[index - 1].ChallengeKey} must sort before {entries[index].ChallengeKey}");
        }
    }

    [Fact]
    public async Task CSharp_example_harness_runs_reference_solution_for_every_example()
    {
        var entry = CodingChallengeCatalog.Get(CSharpKey);
        IReadOnlyList<CodingExample> examples =
        [
            new("Solution.DistinctInOrder(new[] { 3, 1, 3, 2, 1 })", "[3, 1, 2]", "Keeps the first occurrence of each value."),
            new("Solution.DistinctInOrder(Array.Empty<int>())", "[]", "No values produces an empty array."),
            new("Solution.DistinctInOrder(null!)", "throws ArgumentNullException", "Rejects a null array."),
        ];

        var result = await RunExamplesAsync(entry, examples, entry.Harness.ReferenceSolution);

        Assert.Equal(CodeExecutionStatus.Passed, result.Status);
        Assert.Equal(3, result.PassedTests);
        Assert.Equal(3, result.TotalTests);
        Assert.Equal(["Example 1", "Example 2", "Example 3"], result.Tests.Select(test => test.Name).ToArray());
        Assert.All(result.Tests, test => Assert.True(test.Passed));
        Assert.All(result.Tests, test => Assert.Equal(string.Empty, test.Message));
        Assert.Null(result.CompileError);
        Assert.Null(result.RuntimeError);
    }

    [Fact]
    public async Task Python_example_harness_runs_reference_solution_for_every_example()
    {
        var entry = CodingChallengeCatalog.Get(PythonKey);
        IReadOnlyList<CodingExample> examples =
        [
            new("top_k_tokens(\"b a b c a b\", 2)", "[\"b\",\"a\"]", "Orders by count then token."),
            new("top_k_tokens(\"\", 3)", "[]", "An empty text returns an empty list."),
            new("top_k_tokens(\"AI, ai! ML ml ml\", 2)", "[\"ml\",\"ai\"]", "Ignores case and punctuation."),
        ];

        var result = await RunExamplesAsync(entry, examples, entry.Harness.ReferenceSolution);

        Assert.Equal(CodeExecutionStatus.Passed, result.Status);
        Assert.Equal(3, result.PassedTests);
        Assert.Equal(3, result.TotalTests);
        Assert.Equal(["Example 1", "Example 2", "Example 3"], result.Tests.Select(test => test.Name).ToArray());
        Assert.All(result.Tests, test => Assert.True(test.Passed));
        Assert.All(result.Tests, test => Assert.Equal(string.Empty, test.Message));
    }

    [Fact]
    public async Task Example_harness_reports_failed_example_name_and_message_for_wrong_expected_output()
    {
        var entry = CodingChallengeCatalog.Get(CSharpKey);
        IReadOnlyList<CodingExample> examples =
        [
            new("Solution.DistinctInOrder(new[] { 3, 1, 3, 2, 1 })", "[3,1]", "Wrong expected output."),
            new("Solution.DistinctInOrder(Array.Empty<int>())", "[]", "No values produces an empty array."),
        ];

        var result = await RunExamplesAsync(entry, examples, entry.Harness.ReferenceSolution);

        Assert.Equal(CodeExecutionStatus.Failed, result.Status);
        Assert.Equal(1, result.PassedTests);
        Assert.False(result.Tests[0].Passed);
        Assert.Equal("Example 1", result.Tests[0].Name);
        Assert.False(string.IsNullOrWhiteSpace(result.Tests[0].Message));
        Assert.True(result.Tests[1].Passed);
        Assert.Equal(string.Empty, result.Tests[1].Message);
    }

    [Fact]
    public async Task Example_comparison_accepts_numbers_within_tolerance_and_rejects_beyond()
    {
        var entry = CodingChallengeCatalog.Get("cosine-similarity");
        const string code = "def cosine_similarity(a, b):\n    return 0.8\n";

        var within = await RunExamplesAsync(entry, [new("cosine_similarity([1.0], [1.0])", "0.8000000005", "Near enough.")], code);
        Assert.Equal(CodeExecutionStatus.Passed, within.Status);

        var beyond = await RunExamplesAsync(entry, [new("cosine_similarity([1.0], [1.0])", "0.800000002", "Too far.")], code);
        Assert.Equal(CodeExecutionStatus.Failed, beyond.Status);
    }

    [Fact]
    public async Task Example_comparison_distinguishes_booleans_from_numbers()
    {
        var entry = CodingChallengeCatalog.Get(CSharpKey);
        const string boolCode = "public static class Solution\n{\n    public static bool DistinctInOrder(int[] values) => true;\n}\n";
        const string arrayCode = "public static class Solution\n{\n    public static bool[] DistinctInOrder(int[] values) => new[] { true, false };\n}\n";

        var numberForBool = await RunExamplesAsync(entry, [new("Solution.DistinctInOrder(new[] { 1 })", "1", "Wrong kind.")], boolCode);
        Assert.Equal(CodeExecutionStatus.Failed, numberForBool.Status);

        var matchingBool = await RunExamplesAsync(entry, [new("Solution.DistinctInOrder(new[] { 1 })", "true", "Matching bool.")], boolCode);
        Assert.Equal(CodeExecutionStatus.Passed, matchingBool.Status);

        var mixedKinds = await RunExamplesAsync(entry, [new("Solution.DistinctInOrder(new[] { 1 })", "[true,0]", "Zero is not false.")], arrayCode);
        Assert.Equal(CodeExecutionStatus.Failed, mixedKinds.Status);

        var matchingArray = await RunExamplesAsync(entry, [new("Solution.DistinctInOrder(new[] { 1 })", "[true,false]", "Matching bools.")], arrayCode);
        Assert.Equal(CodeExecutionStatus.Passed, matchingArray.Status);
    }

    [Fact]
    public async Task Example_comparison_normalizes_csharp_tuples_and_enumerables_to_arrays()
    {
        var entry = CodingChallengeCatalog.Get(CSharpKey);
        const string tupleCode = "public static class Solution\n{\n    public static (int, int) DistinctInOrder(int[] values) => (0, 10);\n}\n";
        const string enumerableCode = "using System.Collections.Generic;\npublic static class Solution\n{\n    public static IEnumerable<bool?> DistinctInOrder(int[] values) { yield return true; yield return null; }\n}\n";

        var tuple = await RunExamplesAsync(entry, [new("Solution.DistinctInOrder(new[] { 1 })", "[0,10]", "Tuple becomes array.")], tupleCode);
        Assert.Equal(CodeExecutionStatus.Passed, tuple.Status);

        var enumerable = await RunExamplesAsync(entry, [new("Solution.DistinctInOrder(new[] { 1 })", "[true,null]", "Enumerable becomes array.")], enumerableCode);
        Assert.Equal(CodeExecutionStatus.Passed, enumerable.Status);
    }

    [Fact]
    public async Task Example_comparison_normalizes_python_tuples_to_arrays()
    {
        var entry = CodingChallengeCatalog.Get(PythonKey);
        const string code = "def top_k_tokens(text, k):\n    return (0, 10)\n";

        var result = await RunExamplesAsync(entry, [new("top_k_tokens(\"a\", 1)", "[0,10]", "Tuple becomes array.")], code);

        Assert.Equal(CodeExecutionStatus.Passed, result.Status);
    }

    [Fact]
    public async Task Example_comparison_requires_exact_exception_type()
    {
        var csharp = CodingChallengeCatalog.Get(CSharpKey);
        const string nullCode = "using System;\npublic static class Solution\n{\n    public static int[] DistinctInOrder(int[] values) { throw new ArgumentNullException(nameof(values)); }\n}\n";

        var subclassRejected = await RunExamplesAsync(csharp, [new("Solution.DistinctInOrder(null!)", "throws ArgumentException", "Base type must not match.")], nullCode);
        Assert.Equal(CodeExecutionStatus.Failed, subclassRejected.Status);

        var exactCSharp = await RunExamplesAsync(csharp, [new("Solution.DistinctInOrder(null!)", "throws ArgumentNullException", "Exact type matches.")], nullCode);
        Assert.Equal(CodeExecutionStatus.Passed, exactCSharp.Status);

        var python = CodingChallengeCatalog.Get(PythonKey);
        const string keyErrorCode = "def top_k_tokens(text, k):\n    raise KeyError('missing')\n";

        var valueErrorRejected = await RunExamplesAsync(python, [new("top_k_tokens(\"a\", 1)", "throws ValueError", "Different hierarchy.")], keyErrorCode);
        Assert.Equal(CodeExecutionStatus.Failed, valueErrorRejected.Status);

        var lookupSubclassRejected = await RunExamplesAsync(python, [new("top_k_tokens(\"a\", 1)", "throws LookupError", "Subclass must not match.")], keyErrorCode);
        Assert.Equal(CodeExecutionStatus.Failed, lookupSubclassRejected.Status);

        const string lookupCode = "def top_k_tokens(text, k):\n    raise LookupError('missing')\n";
        var exactPython = await RunExamplesAsync(python, [new("top_k_tokens(\"a\", 1)", "throws LookupError", "Exact type matches.")], lookupCode);
        Assert.Equal(CodeExecutionStatus.Passed, exactPython.Status);
    }
}
