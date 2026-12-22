using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Glossary;

public sealed class GlossaryTermProgress : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public string TermId { get; set; } = string.Empty;

    public string? Rating { get; set; }

    public DateTimeOffset? RatedAt { get; set; }

    public bool Saved { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
