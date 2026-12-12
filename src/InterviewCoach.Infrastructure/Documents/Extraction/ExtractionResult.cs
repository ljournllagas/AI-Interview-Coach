namespace InterviewCoach.Infrastructure.Documents.Extraction;

public sealed record ExtractionResult(string Status, string? Error, string? Text, string ParserVersion);
