namespace InterviewCoach.Domain.Deletion;

public sealed class DeletionTombstone
{
    public Guid? UserId { get; set; }

    public Guid Id { get; set; }

    public string EntityType { get; set; } = string.Empty;

    public string EntityId { get; set; } = string.Empty;

    public DateTimeOffset DeletedAt { get; set; }

    public string? R2LedgerKey { get; set; }
}

