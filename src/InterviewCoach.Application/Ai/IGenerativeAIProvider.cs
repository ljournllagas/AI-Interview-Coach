namespace InterviewCoach.Application.Ai;

public interface IGenerativeAIProvider
{
    Task<StructuredResult<T>> GenerateStructuredAsync<T>(
        StructuredRequest request,
        CancellationToken cancellationToken);
}

public sealed record StructuredRequest(
    string OperationId,
    string TaskAlias,
    string SystemInstruction,
    string UserContent,
    string ResponseJsonSchema,
    Guid? InterviewId = null);

public sealed record StructuredResult<T>(T Value, string ModelId, int Attempts);

public static class TaskAliases
{
    public const string TextEconomy = "gemini.text.economy";

    public const string TextReasoning = "gemini.text.reasoning";
}
