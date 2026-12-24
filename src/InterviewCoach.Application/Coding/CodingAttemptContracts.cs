using InterviewCoach.Application.Leaderboards;

namespace InterviewCoach.Application.Coding;

public sealed record CodingAttemptInput(string? ChallengeKey, string? Code);

public sealed record CodingAttemptPreviousView(
    Guid Id,
    string Status,
    int PassedTests,
    int TotalTests,
    DateTimeOffset CreatedAt);

public sealed record CodingAttemptView(
    Guid Id,
    string ChallengeKey,
    string ChallengeTitle,
    string Language,
    string CareerProfileKey,
    string Status,
    int PassedTests,
    int TotalTests,
    IReadOnlyList<CodeTestResult> Tests,
    string? CompileError,
    string? RuntimeError,
    bool TimedOut,
    DateTimeOffset CreatedAt,
    CodingAttemptPreviousView? PreviousAttempt,
    CodingFeedbackView? Feedback,
    SignalPointsView? SignalPoints);

public sealed record CodingAttemptHistoryView(
    Guid Id,
    string ChallengeKey,
    string ChallengeTitle,
    string Language,
    string CareerProfileKey,
    string Status,
    int PassedTests,
    int TotalTests,
    IReadOnlyList<CodeTestResult> Tests,
    string? CompileError,
    string? RuntimeError,
    bool TimedOut,
    DateTimeOffset CreatedAt,
    CodingAttemptPreviousView? PreviousAttempt,
    CodingFeedbackView? Feedback,
    string Code);

public sealed record CodingSolutionView(
    string ChallengeKey,
    string Language,
    string ReferenceSolution,
    string Explanation,
    string TimeComplexity,
    string SpaceComplexity);

public static class CodingAttemptErrors
{
    public static readonly (int Status, string Code, string Detail) NotFound =
        (404, "CODING_ATTEMPT_NOT_FOUND", "Coding attempt not found.");

    public static readonly (int Status, string Code, string Detail) ChallengeNotFound =
        (404, "CODING_CHALLENGE_NOT_FOUND", "Coding challenge not found.");

    public static readonly (int Status, string Code, string Detail) RunnerUnavailable =
        (503, "CODING_RUNNER_UNAVAILABLE", "The code runner is unavailable. Try again.");

    public static readonly (int Status, string Code, string Detail) SolutionLocked =
        (403, "CODING_SOLUTION_LOCKED", "Run tests on this challenge at least once to unlock the reference solution.");
}
