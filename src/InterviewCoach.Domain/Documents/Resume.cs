using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Documents;

public sealed class Resume : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    public string Status { get; set; } = "active";

    public int LatestVersionNumber { get; set; } = 1;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

