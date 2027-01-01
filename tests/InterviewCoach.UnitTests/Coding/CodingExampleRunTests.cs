using InterviewCoach.Application.Coding;
using InterviewCoach.Infrastructure.Coding;
using Microsoft.Extensions.Options;

namespace InterviewCoach.UnitTests.Coding;

public sealed class CodingExampleRunTests
{
    private const string PythonKey = "top-k-tokens";
    private const string CSharpKey = "distinct-in-order";

    private static Task<CodeExecutionResult> RunAsync(string key, string code, int timeoutSeconds = 30, CancellationToken? ct = null) =>
        new ProcessCodeExecutionRunner(Options.Create(new CodingRunnerOptions { TimeoutSeconds = timeoutSeconds }))
            .RunAsync(new CodeExecutionRequest(key, code), ct ?? TestContext.Current.CancellationToken);

    private static string CSharp(string returnType, string body) =>
        $"using System;\nusing System.Collections.Generic;\nusing System.Linq;\npublic static class Solution\n{{\n    public static {returnType} DistinctInOrder(int[] values)\n    {{\n        {body}\n    }}\n}}\n";

    private static async Task<string> ActualAsync(string key, string code, string input, string output)
    {
        var entry = CodingChallengeCatalog.Get(key);
        var (source, names) = CodingExampleHarness.Build(entry, [new CodingExample(input, output, "An example.")]);
        var result = await new ProcessCodeExecutionRunner(Options.Create(new CodingRunnerOptions { TimeoutSeconds = 60 }))
            .RunHarnessForTestAsync(entry, source, names, code, TestContext.Current.CancellationToken);
        Assert.Equal(CodeExecutionStatus.Failed, result.Status);
        return Assert.Single(result.Tests).Message;
    }

    private static Task<string> PythonActualAsync(string body) =>
        ActualAsync(PythonKey, $"def top_k_tokens(text, k):\n    {body}\n", "top_k_tokens(\"a\", 1)", "\"expected\"");

    private static Task<string> CSharpActualAsync(string returnType, string body) =>
        ActualAsync(CSharpKey, CSharp(returnType, body), "Solution.DistinctInOrder(new[] { 1 })", "\"expected\"");

    [Fact]
    public async Task Failed_python_run_returns_every_example_with_its_actual_result()
    {
        // Wrong order, and a raise for an empty text.
        const string code = "def top_k_tokens(text, k):\n    if not text:\n        raise KeyError('secret detail')\n    return ['ä', 1.5, None, True][:k] if 'b' in text else []\n";

        var result = await RunAsync(PythonKey, code);

        Assert.Equal(CodeExecutionStatus.Failed, result.Status);
        Assert.Equal(4, result.Tests.Count);
        Assert.All(result.Tests.Where(test => !test.Passed), test => Assert.Equal("Output did not match expected behavior.", test.Message));
        Assert.Equal(
            [
                new CodeExampleResult("top_k_tokens(\"b a b c a b\", 2)", "[\"b\",\"a\"]", "[\"ä\",1.5]", false),
                new CodeExampleResult("top_k_tokens(\"AI, ai! ML ml ml\", 2)", "[\"ml\",\"ai\"]", "[]", false),
                new CodeExampleResult("top_k_tokens(\"one two\", 0)", "[]", "[]", true),
                new CodeExampleResult("top_k_tokens(\"\", 3)", "[]", "throws KeyError", false),
            ],
            result.Examples);
    }

    [Fact]
    public async Task Failed_csharp_run_returns_every_example_with_its_actual_result()
    {
        var result = await RunAsync(CSharpKey, CSharp("int[]", "return values.OrderBy(value => value).Distinct().ToArray();"));

        Assert.Equal(CodeExecutionStatus.Failed, result.Status);
        Assert.Equal(
            [
                new CodeExampleResult("Solution.DistinctInOrder(new[] { 3, 1, 3, 2, 1 })", "[3,1,2]", "[1,2,3]", false),
                new CodeExampleResult("Solution.DistinctInOrder(Array.Empty<int>())", "[]", "[]", true),
                new CodeExampleResult("Solution.DistinctInOrder(new[] { 4, 4, 4 })", "[4]", "[4]", true),
                new CodeExampleResult("Solution.DistinctInOrder(null!)", "throws ArgumentNullException", "throws ArgumentNullException", true),
            ],
            result.Examples);
    }

    [Fact]
    public async Task Code_that_stores_its_hidden_inputs_cannot_return_them_in_an_example()
    {
        const string code = "seen = []\ndef top_k_tokens(text, k):\n    seen.append(text)\n    return list(seen)\n";

        var result = await RunAsync(PythonKey, code);

        Assert.Equal("[\"b a b c a b\"]", result.Examples[0].Actual);
        Assert.Equal("[\"b a b c a b\",\"AI, ai! ML ml ml\",\"one two\",\"\"]", result.Examples[3].Actual);
    }

    [Theory]
    [InlineData("while True: pass")]
    [InlineData("import os; os._exit(3)")]
    public async Task Example_run_that_hangs_or_crashes_keeps_the_failed_result_and_has_no_examples(string body)
    {
        // The code behaves only while the hidden harness calls it, so that run fails and the example run breaks.
        var code = "def top_k_tokens(text, k):\n    if text == 'b a b c a b' and k == 2 and _examples():\n        " + body
            + "\n    return None\n\ndef _examples():\n    with open('harness.py', encoding='utf-8') as handle:\n        return 'Example 1' in handle.read()\n";

        var result = await RunAsync(PythonKey, code, timeoutSeconds: 3);

        Assert.Equal(CodeExecutionStatus.Failed, result.Status);
        Assert.Equal(4, result.TotalTests);
        Assert.Equal(4, result.Tests.Count);
        Assert.False(result.TimedOut);
        Assert.Empty(result.Examples);
    }

    [Theory]
    [InlineData("reference", CodeExecutionStatus.Passed)]
    [InlineData("raise ValueError('boom')\n", CodeExecutionStatus.RuntimeError)]
    [InlineData("def top_k_tokens(text, k):\n    return [\n", CodeExecutionStatus.CompileError)]
    public async Task Other_statuses_have_no_examples(string code, CodeExecutionStatus status)
    {
        var result = await RunAsync(PythonKey, code == "reference" ? CodingChallengeCatalog.Get(PythonKey).Harness.ReferenceSolution : code);

        Assert.Equal(status, result.Status);
        Assert.Empty(result.Examples);
    }

    [Fact]
    public async Task Cancelling_during_the_example_run_still_cancels()
    {
        using var cancel = new CancellationTokenSource();
        var marker = Path.Combine(Path.GetTempPath(), $"interviewcoach-example-{Guid.NewGuid():N}");
        var code = "import time\ndef top_k_tokens(text, k):\n    if 'Example 1' in open('harness.py', encoding='utf-8').read():\n        open(r'" + marker
            + "', 'w').close()\n        time.sleep(60)\n    return None\n";
        try
        {
            var run = RunAsync(PythonKey, code, timeoutSeconds: 60, cancel.Token);
            while (!File.Exists(marker) && !run.IsCompleted)
            {
                await Task.Delay(50, TestContext.Current.CancellationToken);
            }

            Assert.False(run.IsCompleted);
            await cancel.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
        }
        finally
        {
            File.Delete(marker);
        }
    }

    [Theory]
    [InlineData("return {'b', 'a'}", "<set>")]
    [InlineData("return float('nan')", "<float>")]
    [InlineData("return [{1}]", "<list>")]
    [InlineData("return {'é😀': (1, 2.5)}", "{\"é😀\":[1,2.5]}")]
    [InlineData("return '\\ud800'", "\"\uFFFD\"")]
    public async Task Python_actual_values(string body, string expected)
    {
        Assert.Equal(expected, await PythonActualAsync(body));
    }

    [Theory]
    [InlineData("object", "return new object();", "<Object>")]
    [InlineData("double", "return double.NaN;", "<Double>")]
    [InlineData("object", "return new List<object> { new object() };", "<List>")]
    [InlineData("object", "return new Dictionary<string, object?> { [\"é😀\"] = new[] { 1, 2 }, [\"<b>\"] = null };", "{\"é😀\":[1,2],\"<b>\":null}")]
    [InlineData("object", "throw new InvalidOperationException(\"secret\");", "throws InvalidOperationException")]
    public async Task CSharp_actual_values(string returnType, string body, string expected)
    {
        Assert.Equal(expected, await CSharpActualAsync(returnType, body));
    }

    [Fact]
    public async Task Long_actual_values_keep_299_characters_and_an_ellipsis()
    {
        var expected = "\"" + new string('a', 298) + "…";

        Assert.Equal(expected, await PythonActualAsync("return 'a' * 299"));
        Assert.Equal(expected, await CSharpActualAsync("string", "return new string('a', 299);"));
        Assert.Equal("\"" + new string('a', 298) + "\"", await PythonActualAsync("return 'a' * 298"));
    }
}
