namespace InterviewCoach.Infrastructure.Ai;

public sealed record GeminiErrorInfo(GeminiErrorKind Kind, string? Tier, int? RetryAfterSeconds);
