using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Content;

/// <summary>A user's report of a wrong or unclear content item. One row per user and item.</summary>
public sealed class ContentReport : IUserOwned
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public required string ContentType { get; set; }
    public required string ContentId { get; set; }
    public required string Reason { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
