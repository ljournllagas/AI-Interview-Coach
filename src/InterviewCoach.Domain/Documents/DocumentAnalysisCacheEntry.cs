using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Documents;

public sealed class DocumentAnalysisCacheEntry : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public string Kind { get; set; } = string.Empty;

    public string TextHash { get; set; } = string.Empty;

    public string ParserVersion { get; set; } = string.Empty;

    public string PromptVersion { get; set; } = string.Empty;

    public string ModelId { get; set; } = string.Empty;

    public string Analysis { get; set; } = "{}";

    public bool Edited { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

