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

    [Theory]
    [InlineData("group-totals")]
    [InlineData("rate-limit-window")]
    [InlineData("text-chunk-overlap")]
    [InlineData("reciprocal-rank-fusion")]
    [InlineData("allocate-cost")]
    [InlineData("partition-late-events")]
    [InlineData("normalize-features")]
    [InlineData("error-budget-minutes")]
    [InlineData("redact-query-secrets")]
    [InlineData("eval-pass-at-k")]
    [InlineData("tool-loop-budget")]
    [InlineData("keyset-page-filter")]
    [InlineData("outbox-dispatch-plan")]
    [InlineData("idempotency-key-replay")]
    [InlineData("select-standby-region")]
    [InlineData("untagged-resources")]
    [InlineData("schema-drift-fields")]
    [InlineData("upsert-latest-rows")]
    [InlineData("probability-log-loss")]
    [InlineData("prune-stale-versions")]
    [InlineData("rollout-canary-decision")]
    [InlineData("slo-window-burn")]
    [InlineData("required-scope-gaps")]
    [InlineData("rotate-due-keys")]
    [InlineData("plan-failover-cutover")]
    [InlineData("streaming-window-totals")]
    [InlineData("reliability-calibration-error")]
    [InlineData("merged-downtime-minutes")]
    [InlineData("verify-audit-chain")]
    public async Task Added_reference_solutions_pass_all_tests(string key)
    {
        var entry = CodingChallengeCatalog.Get(key);

        var result = await Runner().RunAsync(
            new CodeExecutionRequest(entry.Challenge.Key, entry.Harness.ReferenceSolution),
            TestContext.Current.CancellationToken);

        Assert.Equal(CodeExecutionStatus.Passed, result.Status);
        Assert.Equal(4, result.PassedTests);
        Assert.Equal(4, result.TotalTests);
        Assert.All(result.Tests, test => Assert.True(test.Passed));
    }

    [Fact]
    public async Task Idempotency_key_replay_starter_code_fails_every_hidden_test()
    {
        var entry = CodingChallengeCatalog.Get("idempotency-key-replay");

        var result = await Runner().RunAsync(
            new CodeExecutionRequest(entry.Challenge.Key, entry.Challenge.StarterCode),
            TestContext.Current.CancellationToken);

        Assert.Equal(CodeExecutionStatus.Failed, result.Status);
        Assert.Equal(0, result.PassedTests);
        Assert.Equal(4, result.TotalTests);
        Assert.Equal(entry.Harness.TestNames, result.Tests.Select(test => test.Name).ToArray());
        Assert.Null(result.CompileError);
        Assert.Null(result.RuntimeError);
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
        var challenge = new CodingChallenge("tamper", "Tamper", "python", "ai-engineer", "AI Engineer", "d", "def run():\n    return True\n", "run", "easy", ["dotnet.api-design-validation"]);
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
    public async Task Csharp_runs_without_python_and_python_runs_without_dotnet()
    {
        var csharp = CodingChallengeCatalog.Get("distinct-in-order");
        var csharpResult = await Runner(python: "missing-python-tool-xyz").RunAsync(
            new CodeExecutionRequest("distinct-in-order", csharp.Harness.ReferenceSolution),
            TestContext.Current.CancellationToken);
        Assert.Equal(CodeExecutionStatus.Passed, csharpResult.Status);

        var python = CodingChallengeCatalog.Get("top-k-tokens");
        var pythonResult = await Runner(dotnet: "missing-dotnet-tool-xyz").RunAsync(
            new CodeExecutionRequest("top-k-tokens", python.Harness.ReferenceSolution),
            TestContext.Current.CancellationToken);
        Assert.Equal(CodeExecutionStatus.Passed, pythonResult.Status);
    }

    [Fact]
    public async Task Wrong_non_required_tool_does_not_block_other_language()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"coding-tool-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            string fake;
            if (OperatingSystem.IsWindows())
            {
                fake = Path.Combine(dir, "fake-python.cmd");
                await File.WriteAllTextAsync(fake, "@echo off\r\necho Python 3.9.0\r\n", TestContext.Current.CancellationToken);
            }
            else
            {
                fake = Path.Combine(dir, "fake-python");
                await File.WriteAllTextAsync(fake, "#!/bin/sh\necho Python 3.9.0\n", TestContext.Current.CancellationToken);
                File.SetUnixFileMode(fake, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }

            var csharp = CodingChallengeCatalog.Get("distinct-in-order");
            var result = await Runner(python: fake).RunAsync(
                new CodeExecutionRequest("distinct-in-order", csharp.Harness.ReferenceSolution),
                TestContext.Current.CancellationToken);
            Assert.Equal(CodeExecutionStatus.Passed, result.Status);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task Python_runs_with_wrong_version_dotnet()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"coding-tool-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            string fake;
            if (OperatingSystem.IsWindows())
            {
                fake = Path.Combine(dir, "fake-dotnet.cmd");
                await File.WriteAllTextAsync(fake, "@echo off\r\necho 8.0.100\r\n", TestContext.Current.CancellationToken);
            }
            else
            {
                fake = Path.Combine(dir, "fake-dotnet");
                await File.WriteAllTextAsync(fake, "#!/bin/sh\necho 8.0.100\n", TestContext.Current.CancellationToken);
                File.SetUnixFileMode(fake, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }

            var python = CodingChallengeCatalog.Get("top-k-tokens");
            var result = await Runner(dotnet: fake).RunAsync(
                new CodeExecutionRequest("top-k-tokens", python.Harness.ReferenceSolution),
                TestContext.Current.CancellationToken);
            Assert.Equal(CodeExecutionStatus.Passed, result.Status);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task Required_python_missing_is_unavailable()
    {
        await Assert.ThrowsAsync<CodeRunnerUnavailableException>(() =>
            Runner(python: "missing-python-tool-xyz").RunAsync(
                new CodeExecutionRequest("top-k-tokens", ""),
                TestContext.Current.CancellationToken));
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
            allowed = {"PATH","SystemRoot","SystemDrive","windir","ProgramFiles","ProgramFiles(x86)","ProgramData","CommonProgramFiles","APPDATA","LOCALAPPDATA","USERNAME","COMPUTERNAME","NUMBER_OF_PROCESSORS","PROCESSOR_ARCHITECTURE","OS","HOME","USERPROFILE","TEMP","TMP","TMPDIR","LANG","DOTNET_ROOT","DOTNET_CLI_HOME","DOTNET_SKIP_FIRST_TIME_EXPERIENCE","DOTNET_NOLOGO","DOTNET_CLI_TELEMETRY_OPTOUT","PYTHONUTF8","PYTHONIOENCODING"}
            keys = {key.upper() for key in os.environ}
            allowed_upper = {key.upper() for key in allowed}
            passed = keys.issubset(allowed_upper) and "INTERVIEWCOACH_TEST_SECRET" not in keys
            payload = {"nonce": sys.argv[1], "expected": 1, "tests": [{"name": "env", "passed": passed, "message": "" if passed else "Environment was not scrubbed."}]}
            with open(sys.argv[2], "w", encoding="utf-8") as handle:
                json.dump(payload, handle)
            sys.exit(0 if passed else 1)
            """;
        var challenge = new CodingChallenge("env-check", "Env Check", "python", "ai-engineer", "AI Engineer", "d", "x = 1\n", "main", "easy", ["dotnet.api-design-validation"]);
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

    [Fact]
    public async Task Python_uncaught_exception_keeps_candidate_frames_and_hides_harness_source()
    {
        const string harness = """
            import json
            import sys
            from solution import boom
            if boom("HIDDEN-INPUT-123") == "SAFE":
                with open(sys.argv[2], "w", encoding="utf-8") as handle:
                    json.dump({"nonce": sys.argv[1], "expected": 1, "tests": [{"name": "boom", "passed": True, "message": ""}]}, handle)
                sys.exit(0)
            sys.exit(1)
            """;
        var entry = new CatalogEntry(
            new CodingChallenge("boom", "Boom", "python", "ai-engineer", "AI Engineer", "d", "def boom(value):\n    return value\n", "boom", "easy", ["dotnet.api-design-validation"]),
            new CodingChallengeHarness("harness.py", "boom", ["boom"], harness, "def boom(value):\n    return 'SAFE'\n"));
        var runner = Runner(resolver: key => key == "boom" ? entry : CodingChallengeCatalog.Find(key));

        var result = await runner.RunAsync(
            new CodeExecutionRequest("boom", "def boom(value):\n    raise ValueError('boom')\n"),
            TestContext.Current.CancellationToken);

        Assert.Equal(CodeExecutionStatus.RuntimeError, result.Status);
        Assert.Contains("solution.py", result.RuntimeError);
        Assert.Contains("ValueError", result.RuntimeError);
        Assert.DoesNotContain("HIDDEN-INPUT-123", result.RuntimeError);
        Assert.DoesNotContain("harness.py", result.RuntimeError);
    }

    [Fact]
    public async Task Malformed_result_value_kinds_are_runtime_error()
    {
        const string harness = """
            import json
            import sys
            from solution import ok
            if ok():
                tests = [{"name": "one", "passed": True, "message": ""}]
                payload = {"nonce": sys.argv[1], "expected": 1, "tests": tests}
                with open(sys.argv[2], "w", encoding="utf-8") as handle:
                    json.dump(payload, handle)
                sys.exit(0)
            with open(sys.argv[2], "w", encoding="utf-8") as handle:
                json.dump({"nonce": 123, "expected": "1", "tests": [{"name": 1, "passed": True, "message": ""}]}, handle)
            sys.exit(1)
            """;
        var entry = new CatalogEntry(
            new CodingChallenge("malformed", "Malformed", "python", "ai-engineer", "AI Engineer", "d", "def ok():\n    return True\n", "ok", "easy", ["dotnet.api-design-validation"]),
            new CodingChallengeHarness("harness.py", "ok", ["one"], harness, "def ok():\n    return True\n"));
        var runner = Runner(resolver: key => key == "malformed" ? entry : CodingChallengeCatalog.Find(key));

        var result = await runner.RunAsync(new CodeExecutionRequest("malformed", "def ok():\n    return False\n"), TestContext.Current.CancellationToken);

        Assert.Equal(CodeExecutionStatus.RuntimeError, result.Status);
        Assert.Contains("could not be verified", result.RuntimeError);
    }

    [Fact]
    public async Task Python_harness_syntax_error_fails_preflight_as_unavailable()
    {
        var entry = new CatalogEntry(
            new CodingChallenge("broken", "Broken", "python", "ai-engineer", "AI Engineer", "d", "def run():\n    return True\n", "run", "easy", ["dotnet.api-design-validation"]),
            new CodingChallengeHarness("harness.py", "run", ["one"], "this is not valid python :::", "def run():\n    return True\n"));
        var runner = Runner(resolver: key => key == "broken" ? entry : CodingChallengeCatalog.Find(key));

        await Assert.ThrowsAsync<CodeRunnerUnavailableException>(() =>
            runner.RunAsync(new CodeExecutionRequest("broken", "def run():\n    return True\n"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Python_indentation_error_is_compile_error()
    {
        var result = await Runner().RunAsync(
            new CodeExecutionRequest("top-k-tokens", "def top_k_tokens(text, k):\nreturn []\n"),
            TestContext.Current.CancellationToken);

        Assert.Equal(CodeExecutionStatus.CompileError, result.Status);
        Assert.Contains("IndentationError", result.CompileError);
    }

    [Fact]
    public async Task Python_tab_error_is_compile_error()
    {
        var result = await Runner().RunAsync(
            new CodeExecutionRequest("top-k-tokens", "def top_k_tokens(text, k):\n\tif True:\n        return []\n    return []\n"),
            TestContext.Current.CancellationToken);

        Assert.Equal(CodeExecutionStatus.CompileError, result.Status);
        Assert.Contains("TabError", result.CompileError);
    }

    [Theory]
    [InlineData("chunk-by-size")]
    [InlineData("merge-intervals")]
    [InlineData("paginate-window")]
    [InlineData("retry-delays")]
    [InlineData("cosine-similarity")]
    [InlineData("token-f1")]
    public async Task Remaining_catalog_reference_solutions_pass_all_tests(string key)
    {
        var entry = CodingChallengeCatalog.Get(key);
        var result = await Runner().RunAsync(
            new CodeExecutionRequest(key, entry.Harness.ReferenceSolution),
            TestContext.Current.CancellationToken);

        Assert.Equal(CodeExecutionStatus.Passed, result.Status);
        Assert.Equal(4, result.PassedTests);
        Assert.Equal(4, result.TotalTests);
    }

    [Fact]
    public async Task Output_cap_drains_large_output_without_blocking()
    {
        const string harness = """
            import json
            import sys
            print("x" * 200000)
            with open(sys.argv[2], "w", encoding="utf-8") as handle:
                json.dump({"nonce": sys.argv[1], "expected": 1, "tests": [{"name": "one", "passed": True, "message": ""}]}, handle)
            sys.exit(0)
            """;
        var entry = new CatalogEntry(
            new CodingChallenge("noisy", "Noisy", "python", "ai-engineer", "AI Engineer", "d", "x = 1\n", "run", "easy", ["dotnet.api-design-validation"]),
            new CodingChallengeHarness("harness.py", "run", ["one"], harness, "x = 1\n"));
        var runner = Runner(resolver: key => key == "noisy" ? entry : CodingChallengeCatalog.Find(key));

        var result = await runner.RunAsync(new CodeExecutionRequest("noisy", "x = 1\n"), TestContext.Current.CancellationToken);

        Assert.Equal(CodeExecutionStatus.Passed, result.Status);
        Assert.Equal(1, result.TotalTests);
    }

    [Fact]
    public async Task Wrong_python_version_is_unavailable()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"coding-tool-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            string script;
            if (OperatingSystem.IsWindows())
            {
                script = Path.Combine(dir, "fake-python.cmd");
                await File.WriteAllTextAsync(script, "@echo off\r\necho Python 3.9.0\r\n", TestContext.Current.CancellationToken);
            }
            else
            {
                script = Path.Combine(dir, "fake-python");
                await File.WriteAllTextAsync(script, "#!/bin/sh\necho Python 3.9.0\n", TestContext.Current.CancellationToken);
                File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }

            await Assert.ThrowsAsync<CodeRunnerUnavailableException>(() =>
                Runner(python: script).RunAsync(new CodeExecutionRequest("top-k-tokens", ""), TestContext.Current.CancellationToken));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task Cancellation_during_execution_propagates()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
        const string code = "def top_k_tokens(text, k):\n    while True:\n        pass\n";

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Runner(timeoutSeconds: 10).RunAsync(new CodeExecutionRequest("top-k-tokens", code), cts.Token));
    }

    [Fact]
    public async Task Forged_stdout_is_ignored_and_failure_message_is_capped()
    {
        const string harness = """
            import json
            import sys
            from solution import ok
            passed = bool(ok())
            message = "" if passed else "x" * 400
            with open(sys.argv[2], "w", encoding="utf-8") as handle:
                json.dump({"nonce": sys.argv[1], "expected": 1, "tests": [{"name": "one", "passed": passed, "message": message}]}, handle)
            sys.exit(0 if passed else 1)
            """;
        var entry = new CatalogEntry(
            new CodingChallenge("cap", "Cap", "python", "ai-engineer", "AI Engineer", "d", "def ok():\n    return True\n", "ok", "easy", ["dotnet.api-design-validation"]),
            new CodingChallengeHarness("harness.py", "ok", ["one"], harness, "def ok():\n    return True\n"));
        var runner = Runner(resolver: key => key == "cap" ? entry : CodingChallengeCatalog.Find(key));
        const string candidate = "import sys\nprint('{\"nonce\":\"wrong\",\"expected\":1,\"tests\":[{\"name\":\"one\",\"passed\":true,\"message\":\"\"}]}')\ndef ok():\n    return False\n";

        var result = await runner.RunAsync(new CodeExecutionRequest("cap", candidate), TestContext.Current.CancellationToken);

        Assert.Equal(CodeExecutionStatus.Failed, result.Status);
        Assert.Single(result.Tests);
        Assert.False(result.Tests[0].Passed);
        Assert.Equal(CodingDiagnostics.MaxMessageCharacters, result.Tests[0].Message.Length);
    }

    [Fact]
    public async Task Result_name_mismatch_is_runtime_error()
    {
        const string harness = """
            import json
            import sys
            from solution import ok
            if ok():
                tests = [{"name": "one", "passed": True, "message": ""}]
                payload = {"nonce": sys.argv[1], "expected": 1, "tests": tests}
                with open(sys.argv[2], "w", encoding="utf-8") as handle:
                    json.dump(payload, handle)
                sys.exit(0)
            tests = [{"name": "wrong", "passed": True, "message": ""}]
            with open(sys.argv[2], "w", encoding="utf-8") as handle:
                json.dump({"nonce": sys.argv[1], "expected": 1, "tests": tests}, handle)
            sys.exit(0)
            """;
        var entry = new CatalogEntry(
            new CodingChallenge("names", "Names", "python", "ai-engineer", "AI Engineer", "d", "def ok():\n    return True\n", "ok", "easy", ["dotnet.api-design-validation"]),
            new CodingChallengeHarness("harness.py", "ok", ["one"], harness, "def ok():\n    return True\n"));
        var runner = Runner(resolver: key => key == "names" ? entry : CodingChallengeCatalog.Find(key));

        var result = await runner.RunAsync(new CodeExecutionRequest("names", "def ok():\n    return False\n"), TestContext.Current.CancellationToken);

        Assert.Equal(CodeExecutionStatus.RuntimeError, result.Status);
        Assert.Contains("could not be verified", result.RuntimeError);
    }

    [Fact]
    public async Task More_than_20_tests_fails_harness_validation()
    {
        var names = string.Join(",", Enumerable.Range(1, 21).Select(index => $"\"t{index}\""));
        var harness = "import json\nimport sys\n" +
            $"names = [{names}]\n" +
            "tests = [{\"name\": name, \"passed\": True, \"message\": \"\"} for name in names]\n" +
            "with open(sys.argv[2], 'w', encoding='utf-8') as handle:\n" +
            "    json.dump({\"nonce\": sys.argv[1], \"expected\": len(tests), \"tests\": tests}, handle)\n" +
            "sys.exit(0)\n";
        var entry = new CatalogEntry(
            new CodingChallenge("many", "Many", "python", "ai-engineer", "AI Engineer", "d", "x = 1\n", "run", "easy", ["dotnet.api-design-validation"]),
            new CodingChallengeHarness("harness.py", "run", Enumerable.Range(1, 21).Select(index => $"t{index}").ToList(), harness, "x = 1\n"));
        var runner = Runner(resolver: key => key == "many" ? entry : CodingChallengeCatalog.Find(key));

        await Assert.ThrowsAsync<CodeRunnerUnavailableException>(() =>
            runner.RunAsync(new CodeExecutionRequest("many", "x = 1\n"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Executable_that_is_not_a_working_tool_is_unavailable()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"coding-tool-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            string script;
            if (OperatingSystem.IsWindows())
            {
                script = Path.Combine(dir, "empty.cmd");
                await File.WriteAllTextAsync(script, "@echo off\r\nexit /b 0\r\n", TestContext.Current.CancellationToken);
            }
            else
            {
                script = Path.Combine(dir, "empty");
                await File.WriteAllTextAsync(script, "#!/bin/sh\nexit 0\n", TestContext.Current.CancellationToken);
                File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }

            await Assert.ThrowsAsync<CodeRunnerUnavailableException>(() =>
                Runner(dotnet: script).RunAsync(new CodeExecutionRequest("distinct-in-order", ""), TestContext.Current.CancellationToken));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public async Task Slow_harness_validation_is_not_capped_at_five_seconds()
    {
        const string harness = """
            import json
            import sys
            import time
            time.sleep(5.5)
            payload = {"nonce": sys.argv[1], "expected": 1, "tests": [{"name": "one", "passed": True, "message": ""}]}
            with open(sys.argv[2], "w", encoding="utf-8") as handle:
                json.dump(payload, handle)
            sys.exit(0)
            """;
        var entry = new CatalogEntry(
            new CodingChallenge("slow-harness", "Slow Harness", "python", "ai-engineer", "AI Engineer", "d", "x = 1\n", "main", "easy", ["dotnet.api-design-validation"]),
            new CodingChallengeHarness("harness.py", "main", ["one"], harness, "x = 1\n"));
        var runner = Runner(timeoutSeconds: 10, resolver: key => key == "slow-harness" ? entry : CodingChallengeCatalog.Find(key));

        var result = await runner.RunAsync(
            new CodeExecutionRequest("slow-harness", "x = 1\n"),
            TestContext.Current.CancellationToken);

        Assert.Equal(CodeExecutionStatus.Passed, result.Status);
    }

    [Fact]
    public async Task Csharp_timeout_during_build_or_run_returns_timeout()
    {
        const string code = "public static class Solution\n{\n    public static int[] DistinctInOrder(int[] values)\n    {\n        while (true) { }\n    }\n}\n";

        var result = await Runner(timeoutSeconds: 3).RunAsync(new CodeExecutionRequest("distinct-in-order", code), TestContext.Current.CancellationToken);

        Assert.Equal(CodeExecutionStatus.Timeout, result.Status);
        Assert.True(result.TimedOut);
    }
}
