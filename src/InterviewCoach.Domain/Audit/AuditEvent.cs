namespace InterviewCoach.Domain.Audit;

public sealed class AuditEvent
{
    public Guid? UserId { get; set; }

    public Guid Id { get; set; }

    public string EventType { get; set; } = string.Empty;

    public string? SubjectType { get; set; }

    public string? SubjectId { get; set; }

    public string Metadata { get; set; } = "{}";

    public DateTimeOffset CreatedAt { get; set; }
}

