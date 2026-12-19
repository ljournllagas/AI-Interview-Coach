using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Coding;

public sealed class CodingAttempt : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public string ChallengeKey { get; set; } = string.Empty;

    public string Language { get; set; } = string.Empty;

    public string CareerProfileKey { get; set; } = string.Empty;

    public string Code { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public int PassedTests { get; set; }

    public int TotalTests { get; set; }

    public string Result { get; set; } = "{}";

    public string? Feedback { get; set; }

    public string? FeedbackPromptVersion { get; set; }

    public string? FeedbackModelId { get; set; }

    public DateTimeOffset? FeedbackAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

