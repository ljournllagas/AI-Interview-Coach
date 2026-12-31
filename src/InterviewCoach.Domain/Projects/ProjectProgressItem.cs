using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Projects;

/// <summary>One ticked check or one saved answer of a guided project. One row per item, so two tabs cannot overwrite each other.</summary>
public sealed class ProjectProgressItem : IUserOwned
{
    public const string Check = "check";

    public const string Answer = "answer";

    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public string ProjectKey { get; set; } = string.Empty;

    public string ItemId { get; set; } = string.Empty;

    public string Kind { get; set; } = Check;

    public string? AnswerText { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
