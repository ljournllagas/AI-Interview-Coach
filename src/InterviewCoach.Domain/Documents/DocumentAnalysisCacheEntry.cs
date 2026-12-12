namespace InterviewCoach.Domain.Documents;

public sealed class DocumentAnalysisCacheEntry
{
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
