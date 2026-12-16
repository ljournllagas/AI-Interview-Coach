using InterviewCoach.Application.Coding;
using InterviewCoach.Infrastructure.Coding;
using Microsoft.Extensions.Options;

namespace InterviewCoach.UnitTests.Coding;

public sealed class CodingChallengeCatalogTests
{
    [Fact]
    public void Catalog_exposes_four_challenges_with_public_views_and_harnesses()
    {
        CodingChallengeCatalog.ValidateCatalog();
        var challenges = CodingChallengeCatalog.Challenges;

        Assert.Equal(4, challenges.Count);
        Assert.Equal(
            ["merge-intervals", "top-k-tokens", "chunk-by-size", "distinct-in-order"],
            CodingChallengeCatalog.PublicViews.Select(view => view.Key).ToArray());
        Assert.Equal(
            ["AI Engineer", "AI Engineer", ".NET Backend Engineer", ".NET Backend Engineer"],
            CodingChallengeCatalog.PublicViews.Select(view => view.CareerProfileDisplayName).ToArray());
        Assert.Equal(
            ["python", "python", "csharp", "csharp"],
            CodingChallengeCatalog.PublicViews.Select(view => view.Language).ToArray());
        foreach (var view in CodingChallengeCatalog.PublicViews)
        {
            Assert.False(string.IsNullOrWhiteSpace(view.Title));
            Assert.False(string.IsNullOrWhiteSpace(view.Description));
            Assert.False(string.IsNullOrWhiteSpace(view.StarterCode));
            Assert.DoesNotContain("Harness", view.StarterCode, StringComparison.OrdinalIgnoreCase);
        }

        var distinct = CodingChallengeCatalog.Get("distinct-in-order");
        Assert.Equal("Solution.DistinctInOrder", distinct.Challenge.EntryPoint);
        Assert.Contains("class Solution", distinct.Challenge.StarterCode);
        Assert.Contains("DistinctInOrder(int[] values)", distinct.Challenge.StarterCode);
        Assert.Equal("Harness.cs", distinct.Harness.FileName);
        Assert.Equal("Solution.DistinctInOrder", distinct.Harness.EntryPoint);
        Assert.Equal(4, distinct.Harness.TestNames.Count);
        Assert.False(string.IsNullOrWhiteSpace(distinct.Harness.Source));
        Assert.False(string.IsNullOrWhiteSpace(distinct.Harness.ReferenceSolution));

        var chunk = CodingChallengeCatalog.Get("chunk-by-size");
        Assert.Contains("class Solution", chunk.Challenge.StarterCode);
        Assert.Contains("ChunkBySize(int[] values, int size)", chunk.Challenge.StarterCode);
        Assert.Equal(4, chunk.Harness.TestNames.Count);

        var tokens = CodingChallengeCatalog.Get("top-k-tokens");
        Assert.Contains("def top_k_tokens(text, k)", tokens.Challenge.StarterCode);
        Assert.Equal("harness.py", tokens.Harness.FileName);
        Assert.Equal(4, tokens.Harness.TestNames.Count);

        var merge = CodingChallengeCatalog.Get("merge-intervals");
        Assert.Contains("def merge_intervals(intervals)", merge.Challenge.StarterCode);
        Assert.Equal(4, merge.Harness.TestNames.Count);
    }

    [Fact]
    public void Runner_options_reject_invalid_timeout()
    {
        Assert.True(CodingRunnerOptions.IsValidTimeout(1));
        Assert.True(CodingRunnerOptions.IsValidTimeout(120));
        Assert.False(CodingRunnerOptions.IsValidTimeout(0));
        Assert.False(CodingRunnerOptions.IsValidTimeout(121));
        Assert.Equal(30, new CodingRunnerOptions().TimeoutSeconds);
    }

    [Theory]
    [InlineData("10.0.100\n", true)]
    [InlineData("8.0.100\n", false)]
    [InlineData("", false)]
    public void Dotnet_sdk_capability_is_detected(string output, bool expected) =>
        Assert.Equal(expected, CodingDiagnostics.IsSupportedDotnetSdk(output));

    [Theory]
    [InlineData("Python 3.11.4", true)]
    [InlineData("Python 3.12.0", true)]
    [InlineData("Python 3.10.9", false)]
    [InlineData("Python 2.7.18", false)]
    [InlineData("", false)]
    public void Python_version_capability_is_detected(string output, bool expected) =>
        Assert.Equal(expected, CodingDiagnostics.IsSupportedPythonVersion(output));

    [Fact]
    public void Build_failure_classifier_separates_compile_errors_from_infrastructure()
    {
        Assert.Equal(
            BuildFailureKind.CompileError,
            CodingDiagnostics.ClassifyBuildFailure("Solution.cs(4,5): error CS1002: ; expected"));
        Assert.Equal(
            BuildFailureKind.CompileError,
            CodingDiagnostics.ClassifyBuildFailure("Solution.cs(4,5): error CS0103: The name 'DOTNET_FOO' does not exist"));
        Assert.Equal(
            BuildFailureKind.CompileError,
            CodingDiagnostics.ClassifyBuildFailure("Solution.cs(4,5): error CS0103: The name 'MSB4236' does not exist"));
        Assert.Equal(
            BuildFailureKind.Infrastructure,
            CodingDiagnostics.ClassifyBuildFailure("MSB4236: The SDK 'Microsoft.NET.Sdk' specified could not be found."));
        Assert.Equal(
            BuildFailureKind.Infrastructure,
            CodingDiagnostics.ClassifyBuildFailure("error NETSDK1045: The current .NET SDK does not support targeting .NET 10.0."));
        Assert.Equal(
            BuildFailureKind.Infrastructure,
            CodingDiagnostics.ClassifyBuildFailure("error NU1101: Unable to find package."));
        Assert.Equal(
            BuildFailureKind.Infrastructure,
            CodingDiagnostics.ClassifyBuildFailure("error DOTNET_HOST_PATH is not set."));
        Assert.Equal(
            BuildFailureKind.Infrastructure,
            CodingDiagnostics.ClassifyBuildFailure("dotnet: not found"));
        Assert.Equal(
            BuildFailureKind.Infrastructure,
            CodingDiagnostics.ClassifyBuildFailure("It was not possible to find any installed .NET SDK"));
    }

    [Fact]
    public void Diagnostics_sanitize_paths_harness_and_use_generic_contract_error()
    {
        var temp = Path.Combine(Path.GetTempPath(), "runner-temp");
        var contract = $"\"{Path.Combine(temp, "Harness.cs")}\"(10,5): error CS0117: 'Solution' does not contain a definition for 'DistinctInOrder'";
        var message = CodingDiagnostics.SanitizeBuildError(contract, temp, "Solution.cs", "Harness.cs");
        Assert.Equal("Solution could not be compiled.", message);
        Assert.DoesNotContain("Harness.cs", message);
        Assert.DoesNotContain(temp, message);

        var candidate = $"\"{Path.Combine(temp, "Solution.cs")}\"(4,5): error CS1002: ; expected";
        var candidateMessage = CodingDiagnostics.SanitizeBuildError(candidate, temp, "Solution.cs", "Harness.cs");
        Assert.Contains("Solution.cs", candidateMessage);
        Assert.DoesNotContain(temp, candidateMessage);

        var runtime = $"Traceback...\n  File \"{Path.Combine(temp, "Harness.cs")}\", line 1\n  File \"{Path.Combine(temp, "solution.py")}\", line 2, in <module>\nZeroDivisionError: division by zero";
        var runtimeMessage = CodingDiagnostics.SanitizeRuntimeError(runtime, temp, "Harness.cs");
        Assert.Contains("ZeroDivisionError", runtimeMessage);
        Assert.DoesNotContain("Harness.cs", runtimeMessage);
        Assert.DoesNotContain(temp, runtimeMessage);
    }

    [Fact]
    public void Output_cap_trims_at_utf8_codepoint_boundary_not_mid_sequence()
    {
        var emoji = System.Text.Encoding.UTF8.GetBytes("a😀b");
        Assert.Equal("a", CodingDiagnostics.DecodeBounded(CodingDiagnostics.TruncateUtf8Bytes(emoji, 4)));
        Assert.Equal("a😀", CodingDiagnostics.DecodeBounded(CodingDiagnostics.TruncateUtf8Bytes(emoji, 5)));
        Assert.Equal(
            CodingDiagnostics.MaxOutputBytes,
            CodingDiagnostics.TruncateUtf8Bytes(new byte[20_000], CodingDiagnostics.MaxOutputBytes).Length);
    }

    [Fact]
    public async Task Preflight_cancellation_propagates_without_running()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var runner = new ProcessCodeExecutionRunner(Options.Create(new CodingRunnerOptions()));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            runner.RunAsync(new CodeExecutionRequest("top-k-tokens", "def top_k_tokens(text, k):\n    return []\n"), cts.Token));
    }

    [Fact]
    public void Message_and_error_caps_are_surrogate_safe()
    {
        Assert.Equal(CodingDiagnostics.MaxMessageCharacters, CodingDiagnostics.TruncateMessage(new string('a', 400)).Length);
        var surrogate = "a" + char.ConvertFromUtf32(0x1F600) + new string('b', 20);
        var truncated = CodingDiagnostics.TruncateSurrogateSafe(surrogate, 2);
        Assert.Equal("a.", truncated);
        Assert.Equal(".", CodingDiagnostics.TruncateSurrogateSafe(surrogate, 1));
        Assert.DoesNotContain("\uFFFD", truncated);
    }
}
