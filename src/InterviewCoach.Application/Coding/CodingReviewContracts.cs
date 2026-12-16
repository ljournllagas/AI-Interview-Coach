namespace InterviewCoach.Application.Coding;

public sealed record CodingReviewTestInput(string? Name, bool Passed, string? Message);

public sealed record CodingReviewPromptInput(
    string? ChallengeKey,
    string? ChallengeTitle,
    string? Description,
    string? Language,
    string? EntryPoint,
    string? Status,
    int PassedTests,
    int TotalTests,
    bool TimedOut,
    IReadOnlyList<CodingReviewTestInput> Tests,
    string? CompileError,
    string? RuntimeError,
    string? Code);

public sealed record CodingReviewModel(
    string? Summary,
    string? RootCause,
    IReadOnlyList<string?>? Suggestions,
    IReadOnlyList<string?>? NextSteps);

public sealed record CodingReviewContent(
    string Summary,
    string RootCause,
    string[] Suggestions,
    string[] NextSteps);

public sealed record CodingFeedbackView(
    string Summary,
    string RootCause,
    string[] Suggestions,
    string[] NextSteps,
    string PromptVersion,
    string ModelId,
    DateTimeOffset CreatedAt);
