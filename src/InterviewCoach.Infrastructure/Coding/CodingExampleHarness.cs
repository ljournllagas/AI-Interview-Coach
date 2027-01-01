using System.Text;
using System.Text.Json;
using InterviewCoach.Application.Coding;

namespace InterviewCoach.Infrastructure.Coding;

/// <summary>Builds a harness that runs code against the public examples only. A failed example carries its actual result as the test message.</summary>
internal static class CodingExampleHarness
{
    private const string ThrowsPrefix = "throws ";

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

            // The framework encoders always escape emoji, and the learner must see them.
            private static string Quote(string text) =>
                "\"" + string.Concat(text.Select(character => character switch
                {
                    '"' => "\\\"",
                    '\\' => "\\\\",
                    '\n' => "\\n",
                    '\r' => "\\r",
                    '\t' => "\\t",
                    < ' ' => $"\\u{(int)character:x4}",
                    _ => character.ToString(),
                })) + "\"";

            private static string ToJson(object? value)
            {
                if (value is null) return "null";
                if (value is bool flag) return flag ? "true" : "false";
                if (value is string text) return Quote(text);
                if (value is char character) return Quote(character.ToString());
                if (value is ITuple tuple)
                {
                    var parts = new List<string>();
                    for (var index = 0; index < tuple.Length; index++) parts.Add(ToJson(tuple[index]));
                    return "[" + string.Join(",", parts) + "]";
                }
                if (value is IDictionary dictionary)
                {
                    var parts = new List<string>();
                    foreach (DictionaryEntry entry in dictionary)
                        parts.Add(ToJson(Convert.ToString(entry.Key, CultureInfo.InvariantCulture) ?? string.Empty) + ":" + ToJson(entry.Value));
                    return "{" + string.Join(",", parts) + "}";
                }
                if (value is IEnumerable sequence)
                {
                    var parts = new List<string>();
                    foreach (var item in sequence) parts.Add(ToJson(item));
                    return "[" + string.Join(",", parts) + "]";
                }
                if (value is double.NaN or double.PositiveInfinity or double.NegativeInfinity or float.NaN or float.PositiveInfinity or float.NegativeInfinity)
                    throw new NoJsonFormException();
                if (value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal)
                    return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "null";
                throw new NoJsonFormException();
            }

            private sealed class NoJsonFormException : Exception;

            private static string TypeName(object value) => value.GetType().Name.Split('`')[0];

            private static string Cut(string text)
            {
                if (text.Length <= 300) return text;
                return text[..(char.IsHighSurrogate(text[298]) ? 298 : 299)] + "…";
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

            private static bool TextMatches(string expected, string actual)
            {
                try
                {
                    using var left = JsonDocument.Parse(expected);
                    using var right = JsonDocument.Parse(actual);
                    return JsonMatches(left.RootElement, right.RootElement);
                }
                catch { return false; }
            }

            public static int Main(string[] args)
            {
                var results = new List<TestResult>();
                void Run(string name, Func<object?> action, string? expected, Type? raises)
                {
                    var passed = false;
                    object? value = null;
                    string actual;
                    try
                    {
                        value = action();
                        actual = ToJson(value);
                        passed = expected is not null && TextMatches(expected, actual);
                    }
                    catch (NoJsonFormException) { actual = "<" + TypeName(value!) + ">"; }
                    catch (Exception error)
                    {
                        actual = "throws " + TypeName(error);
                        passed = error.GetType() == raises;
                    }
                    results.Add(new TestResult(name, passed, passed ? string.Empty : Cut(actual)));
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

        def _show(value):
            try:
                return json.dumps(_normalize(value), ensure_ascii=False, allow_nan=False, separators=(",", ":"))
            except Exception:
                return "<" + type(value).__name__ + ">"

        def _cut(text):
            # The limit counts UTF-16 units, as the reader of the result does.
            units = text.encode("utf-16-le", "surrogatepass")
            if len(units) <= 600:
                return units.decode("utf-16-le", "replace")
            return units[:598].decode("utf-16-le", "ignore") + "…"

        tests = []

        def run(name, action, expected, raises):
            passed = False
            try:
                value = action()
            except Exception as error:
                actual = "throws " + type(error).__name__
                passed = type(error).__name__ == raises
            else:
                actual = _show(value)
                try:
                    passed = expected is not None and bool(_matches(json.loads(expected), _normalize(value)))
                except Exception:
                    passed = False
            tests.append({"name": name, "passed": passed, "message": "" if passed else _cut(actual)})
        """;

    private const string PythonEnd = """
        payload = {"nonce": sys.argv[1], "expected": len(tests), "tests": tests}
        with open(sys.argv[2], "w", encoding="utf-8") as handle:
            json.dump(payload, handle)
        sys.exit(0 if all(item["passed"] for item in tests) else 1)
        """;

    public static (string Source, IReadOnlyList<string> TestNames) Build(
        CatalogEntry entry,
        IReadOnlyList<CodingExample> examples)
    {
        var csharp = entry.Challenge.Language == "csharp";
        var testNames = examples.Select((_, index) => $"Example {index + 1}").ToArray();
        var tests = new StringBuilder();
        for (var index = 0; index < examples.Count; index++)
        {
            var name = JsonSerializer.Serialize(testNames[index]);
            var output = examples[index].Output.Trim();
            var exceptionName = output.StartsWith(ThrowsPrefix, StringComparison.Ordinal) ? output[ThrowsPrefix.Length..] : null;
            var expected = exceptionName is null ? JsonSerializer.Serialize(output) : null;
            tests.Append(csharp
                ? $"        Run({name}, () => {examples[index].Input}, {expected ?? "null"}, {(exceptionName is null ? "null" : $"typeof({exceptionName})")});\n"
                : $"run({name}, lambda: {examples[index].Input}, {expected ?? "None"}, {(exceptionName is null ? "None" : JsonSerializer.Serialize(exceptionName))})\n");
        }

        var source = csharp
            ? CSharpPrelude + "\n" + tests + CSharpEpilogue
            : PythonPrelude.Replace("{FUNCTION}", entry.Challenge.EntryPoint, StringComparison.Ordinal) + "\n" + tests + PythonEnd;
        return (source, testNames);
    }
}
