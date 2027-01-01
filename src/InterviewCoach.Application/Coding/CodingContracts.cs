namespace InterviewCoach.Application.Coding;

public enum CodeExecutionStatus
{
    Passed,
    Failed,
    CompileError,
    RuntimeError,
    Timeout,
}

public sealed record CodingChallenge(
    string Key,
    string Title,
    string Language,
    string CareerProfileKey,
    string CareerProfileDisplayName,
    string Description,
    string StarterCode,
    string EntryPoint,
    string Difficulty,
    IReadOnlyList<string> CompetencyKeys);

public sealed record CodingChallengeHarness(
    string FileName,
    string EntryPoint,
    IReadOnlyList<string> TestNames,
    string Source,
    string ReferenceSolution);

public sealed record CodingChallengeView(
    string Key,
    string Title,
    string Language,
    string CareerProfileKey,
    string CareerProfileDisplayName,
    string Description,
    string StarterCode,
    string Difficulty,
    IReadOnlyList<string> CompetencyKeys,
    IReadOnlyList<CodingExample> Examples,
    IReadOnlyList<string> Hints);

public sealed record CodeExecutionRequest(string ChallengeKey, string Code);

public sealed record CodeTestResult(string Name, bool Passed, string Message);

public sealed record CodeExampleResult(string Input, string Expected, string Actual, bool Passed);

public sealed record CodeExecutionResult(
    CodeExecutionStatus Status,
    int PassedTests,
    int TotalTests,
    IReadOnlyList<CodeTestResult> Tests,
    string? CompileError,
    string? RuntimeError,
    bool TimedOut)
{
    /// <summary>The public examples, run again after a failed run. Empty for each other status.</summary>
    public IReadOnlyList<CodeExampleResult> Examples { get; init; } = [];
}

public interface ICodeExecutionRunner
{
    Task<CodeExecutionResult> RunAsync(CodeExecutionRequest request, CancellationToken cancellationToken);
}

public sealed class CodeRunnerUnavailableException(string message, Exception? inner = null)
    : Exception(message, inner);

public static class CodingStatus
{
    public static string ToWire(CodeExecutionStatus status) => status switch
    {
        CodeExecutionStatus.Passed => "passed",
        CodeExecutionStatus.Failed => "failed",
        CodeExecutionStatus.CompileError => "compile_error",
        CodeExecutionStatus.RuntimeError => "runtime_error",
        CodeExecutionStatus.Timeout => "timeout",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };
}
