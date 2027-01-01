using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Certificates;

/// <summary>A copy of the facts at the time of issue, so that no later event changes it.</summary>
public sealed class Certificate : IUserOwned
{
    public const string CodingTrack = "coding_track";

    public const string PracticeInterview = "practice_interview";

    public const string KnowledgeCheck = "knowledge_check";

    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public string Kind { get; set; } = CodingTrack;

    public string CareerProfileKey { get; set; } = string.Empty;

    public string? TargetLevel { get; set; }

    public string HolderName { get; set; } = string.Empty;

    public string Code { get; set; } = string.Empty;

    public string Facts { get; set; } = "{}";

    public int RulesVersion { get; set; }

    public DateTimeOffset IssuedAt { get; set; }
}
