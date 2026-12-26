using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.JobInterviews;

/// <summary>
/// One real interview that the learner saved. The plan for it is computed on read and never stored.
/// </summary>
public sealed class JobInterview : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public Guid? JobDescriptionId { get; set; }

    public string CareerProfileKey { get; set; } = string.Empty;

    public string TargetLevel { get; set; } = string.Empty;

    public string Label { get; set; } = string.Empty;

    public string RoundType { get; set; } = string.Empty;

    public DateOnly InterviewDate { get; set; }

    public int HoursPerWeek { get; set; }

    public string Status { get; set; } = JobInterviewStatuses.Planned;

    public string? Result { get; set; }

    public string? Notes { get; set; }

    // The version of the record: null until the learner saves or skips it.
    public DateTimeOffset? RecordedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

public static class JobInterviewStatuses
{
    public const string Planned = "planned";
    public const string Done = "done";
    public const string Cancelled = "cancelled";
}

public static class JobInterviewRoundTypes
{
    public const string Screening = "screening";
    public const string Technical = "technical";
    public const string Design = "design";
    public const string Behavioral = "behavioral";
    public const string Final = "final";
    public const string Other = "other";

    public static readonly IReadOnlyList<string> All = [Screening, Technical, Design, Behavioral, Final, Other];
}
