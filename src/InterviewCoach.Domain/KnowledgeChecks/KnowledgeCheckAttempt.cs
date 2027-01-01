using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.KnowledgeChecks;

/// <summary>One learner's questions from one bank, copied at the start, with the learner's answers.</summary>
public sealed class KnowledgeCheckAttempt : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public string CareerProfileKey { get; set; } = string.Empty;

    public string Questions { get; set; } = "{}";

    public string Answers { get; set; } = "{}";

    public int? CorrectCount { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset? SubmittedAt { get; set; }
}
