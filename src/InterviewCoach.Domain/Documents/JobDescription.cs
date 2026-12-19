using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Documents;

public sealed class JobDescription : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public string? Title { get; set; }

    public bool TitleIsUserSet { get; set; }

    public string? Company { get; set; }

    public string Status { get; set; } = "active";

    public int LatestVersionNumber { get; set; } = 1;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

