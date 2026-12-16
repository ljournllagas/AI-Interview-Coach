using InterviewCoach.Application.Coding;
using InterviewCoach.Infrastructure.Coding;
using Microsoft.Extensions.Options;

namespace InterviewCoach.UnitTests.Coding;

public sealed class CodingRunnerTests
{
    private static ProcessCodeExecutionRunner Runner(
        int timeoutSeconds = 30,
        string? dotnet = null,
        string? python = null,
        Func<string, CatalogEntry?>? resolver = null)
    {
        var options = new CodingRunnerOptions
        {
            DotnetExecutable = dotnet ?? "dotnet",
            PythonExecutable = python ?? (OperatingSystem.IsWindows() ? "python" : "python3"),
            TimeoutSeconds = timeoutSeconds,
        };
        return resolver is null
            ? new ProcessCodeExecutionRunner(Options.Create(options))
            : new ProcessCodeExecutionRunner(Options.Create(options), resolver);
    }

    [Fact]
    public async Task Csharp_reference_solution_passes_all_tests()
    {
        var entry = CodingChallengeCatalog.Get("distinct-in-order");

        var result = await Runner().RunAsync(new CodeExecutionRequest(entry.Challenge.Key, entry.Harness.ReferenceSolution), TestContext.Current.CancellationToken);

        Assert.Equal(CodeExecutionStatus.Passed, result.Status);
        Assert.Equal(4, result.PassedTests);
        Assert.Equal(4, result.TotalTests);
        Assert.Equal(entry.Harness.TestNames, result.Tests.Select(test => test.Name).ToArray());
        Assert.All(result.Tests, test => Assert.True(test.Passed));
        Assert.All(result.Tests, test => Assert.Equal(string.Empty, test.Message));
        Assert.Null(result.CompileError);
        Assert.Null(result.RuntimeError);
        Assert.False(result.TimedOut);
    }

    [Fact]
    public async Task Python_reference_solution_passes_all_tests()
    {
        var entry = CodingChallengeCatalog.Get("top-k-tokens");

        var result = await Runner().RunAsync(new CodeExecutionRequest(entry.Challenge.Key, entry.Harness.ReferenceSolution), TestContext.Current.CancellationToken);

        Assert.Equal(CodeExecutionStatus.Passed, result.Status);
        Assert.Equal(4, result.PassedTests);
        Assert.Equal(4, result.TotalTests);
        Assert.All(result.Tests, test => Assert.True(test.Passed));
    }

    [Fact]
    public async Task Csharp_candidate_failure_reports_failed_tests()
    {
        const string code = "using System;\npublic static class Solution\n{\n    public static int[] DistinctInOrder(int[] values)\n    {\n        if (values is null) throw new ArgumentNullException(nameof(values));\n        return values;\n    }\n}\n";

        var result = await Runner().RunAsync(new CodeExecutionRequest("distinct-in-order", code), TestContext.Current.CancellationToken);

        Assert.Equal(CodeExecutionStatus.Failed, result.Status);
        Assert.InRange(result.PassedTests, 0, 3);
        Assert.Equal(4, result.TotalTests);
        Assert.Equal(4, result.Tests.Count);
        Assert.All(result.Tests.Where(test => !test.Passed), test => Assert.False(string.IsNullOrWhiteSpace(test.Message)));
        Assert.All(result.Tests.Where(test => test.Passed), test => Assert.Equal(string.Empty, test.Message));
        Assert.Null(result.CompileError);
        Assert.Null(result.RuntimeError);
    }

    [Fact]
    public async Task Csharp_missing_contract_is_compile_error_with_generic_sanitized_message()
    {
        var result = await Runner().RunAsync(
            new CodeExecutionRequest("distinct-in-order", "public static class Solution\n{\n}\n"),
            TestContext.Current.CancellationToken);

        Assert.Equal(CodeExecutionStatus.CompileError, result.Status);
        Assert.Equal(0, result.PassedTests);
        Assert.Equal(4, result.TotalTests);
        Assert.Empty(result.Tests);
        Assert.Equal("Solution could not be compiled.", result.CompileError);
        Assert.Null(result.RuntimeError);
        Assert.False(result.TimedOut);
    }

    [Fact]
    public async Task Csharp_candidate_compile_error_is_sanitized()
    {
        var result = await Runner().RunAsync(
            new CodeExecutionRequest("distinct-in-order", "public static class Solution { public static int[] DistinctInOrder(int[] values) { return ???; } }"),
            TestContext.Current.CancellationToken);

        Assert.Equal(CodeExecutionStatus.CompileError, result.Status);
        Assert.False(string.IsNullOrWhiteSpace(result.CompileError));
        Assert.DoesNotContain("Harness.cs", result.CompileError);
        Assert.DoesNotContain("interviewcoach-coding-", result.CompileError);
        Assert.True(result.CompileError!.Length <= CodingDiagnostics.MaxErrorCharacters);
    }

    [Fact]
    public async Task Python_syntax_error_is_compile_error_not_runtime()
    {
        var result = await Runner().RunAsync(
            new CodeExecutionRequest("top-k-tokens", "def top_k_tokens(text, k):\n    return [\n"),
            TestContext.Current.CancellationToken);

        Assert.Equal(CodeExecutionStatus.CompileError, result.Status);
        Assert.Contains("SyntaxError", result.CompileError);
        Assert.DoesNotContain("harness.py", result.CompileError);
        Assert.Null(result.RuntimeError);
        Assert.Equal(4, result.TotalTests);
    }

    [Fact]
    public async Task Python_runtime_exception_is_runtime_error_sanitized()
    {
        const string code = "raise ValueError('boom')\n";

        var result = await Runner().RunAsync(new CodeExecutionRequest("top-k-tokens", code), TestContext.Current.CancellationToken);

        Assert.Equal(CodeExecutionStatus.RuntimeError, result.Status);
        Assert.False(string.IsNullOrWhiteSpace(result.RuntimeError));
        Assert.Contains("ValueError", result.RuntimeError);
        Assert.DoesNotContain("harness.py", result.RuntimeError);
        Assert.Empty(result.Tests);
        Assert.Equal(4, result.TotalTests);
    }

    [Fact]
    public async Task Python_early_exit_without_result_is_runtime_error()
    {
        const string code = "raise SystemExit(0)\n";

        var result = await Runner().RunAsync(new CodeExecutionRequest("top-k-tokens", code), TestContext.Current.CancellationToken);

        Assert.Equal(CodeExecutionStatus.RuntimeError, result.Status);
        Assert.False(string.IsNullOrWhiteSpace(result.RuntimeError));
        Assert.Empty(result.Tests);
    }

    [Fact]
    public async Task Python_timeout_kills_run_and_returns_timeout()
    {
        const string code = "def top_k_tokens(text, k):\n    while True:\n        pass\n";

        var result = await Runner(timeoutSeconds: 1).RunAsync(
            new CodeExecutionRequest("top-k-tokens", code),
            TestContext.Current.CancellationToken);

        Assert.Equal(CodeExecutionStatus.Timeout, result.Status);
        Assert.True(result.TimedOut);
        Assert.Equal(0, result.PassedTests);
        Assert.Equal(4, result.TotalTests);
        Assert.Empty(result.Tests);
        Assert.Null(result.CompileError);
        Assert.Null(result.RuntimeError);
    }

    [Fact]
    public async Task Forged_nonce_result_is_runtime_error()
    {
        const string harness = """
            import json
            import sys
            from solution import run
            passed = bool(run())
            nonce = sys.argv[1] if passed else "wrong"
            tests = [{"name": "one", "passed": passed, "message": "" if passed else "Output did not match expected behavior."}]
            with open(sys.argv[2], "w", encoding="utf-8") as handle:
                json.dump({"nonce": nonce, "expected": 1, "tests": tests}, handle)
            sys.exit(0 if passed else 1)
            """;
        var challenge = new CodingChallenge("tamper", "Tamper", "python", "ai-engineer", "AI Engineer", "d", "def run():\n    return True\n", "run");
        var entry = new CatalogEntry(
            challenge,
            new CodingChallengeHarness("harness.py", "run", ["one"], harness, "def run():\n    return True\n"));
        var runner = Runner(resolver: key => key == "tamper" ? entry : CodingChallengeCatalog.Find(key));

        var result = await runner.RunAsync(new CodeExecutionRequest("tamper", "def run():\n    return False\n"), TestContext.Current.CancellationToken);

        Assert.Equal(CodeExecutionStatus.RuntimeError, result.Status);
        Assert.Contains("could not be verified", result.RuntimeError);
    }

    [Fact]
    public async Task Harness_reference_validation_failure_is_unavailable()
    {
        var original = CodingChallengeCatalog.Get("distinct-in-order");
        var broken = original with { Harness = original.Harness with { ReferenceSolution = original.Challenge.StarterCode } };
        var runner = Runner(resolver: key => key == "distinct-in-order" ? broken : CodingChallengeCatalog.Find(key));

        await Assert.ThrowsAsync<CodeRunnerUnavailableException>(() =>
            runner.RunAsync(new CodeExecutionRequest("distinct-in-order", original.Harness.ReferenceSolution), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Missing_executable_is_unavailable()
    {
        var runner = Runner(dotnet: "definitely-missing-dotnet-tool-xyz");

        await Assert.ThrowsAsync<CodeRunnerUnavailableException>(() =>
            runner.RunAsync(new CodeExecutionRequest("distinct-in-order", ""), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Wrong_tool_capability_is_unavailable()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"coding-tool-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            string script;
            if (OperatingSystem.IsWindows())
            {
                script = Path.Combine(dir, "fake-dotnet.cmd");
                await File.WriteAllTextAsync(script, "@echo off\r\necho 8.0.100\r\n", TestContext.Current.CancellationToken);
            }
            else
            {
                script = Path.Combine(dir, "fake-dotnet");
                await File.WriteAllTextAsync(script, "#!/bin/sh\necho 8.0.100\n", TestContext.Current.CancellationToken);
                File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }

            var runner = Runner(dotnet: script);

            await Assert.ThrowsAsync<CodeRunnerUnavailableException>(() =>
                runner.RunAsync(new CodeExecutionRequest("distinct-in-order", ""), TestContext.Current.CancellationToken));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task Environment_is_scrubbed_and_temp_directory_is_removed()
    {
        const string harness = """
            import json
            import os
            import sys
            passed = "INTERVIEWCOACH_TEST_SECRET" not in os.environ
            payload = {"nonce": sys.argv[1], "expected": 1, "tests": [{"name": "env", "passed": passed, "message": "" if passed else "Secret leaked."}]}
            with open(sys.argv[2], "w", encoding="utf-8") as handle:
                json.dump(payload, handle)
            sys.exit(0 if passed else 1)
            """;
        var challenge = new CodingChallenge("env-check", "Env Check", "python", "ai-engineer", "AI Engineer", "d", "x = 1\n", "main");
        var entry = new CatalogEntry(
            challenge,
            new CodingChallengeHarness("harness.py", "main", ["env"], harness, "x = 1\n"));
        var runner = Runner(resolver: key => key == "env-check" ? entry : CodingChallengeCatalog.Find(key));
        Environment.SetEnvironmentVariable("INTERVIEWCOACH_TEST_SECRET", "secret-value");
        try
        {
            var before = Directory.GetDirectories(Path.GetTempPath(), "interviewcoach-coding-*");
            var result = await runner.RunAsync(new CodeExecutionRequest("env-check", "x = 1\n"), TestContext.Current.CancellationToken);
            var after = Directory.GetDirectories(Path.GetTempPath(), "interviewcoach-coding-*");

            Assert.Equal(CodeExecutionStatus.Passed, result.Status);
            Assert.Equal(before.Length, after.Length);
        }
        finally
        {
            Environment.SetEnvironmentVariable("INTERVIEWCOACH_TEST_SECRET", null);
        }
    }
}
