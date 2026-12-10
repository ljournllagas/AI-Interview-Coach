namespace InterviewCoach.Application.Ai;

public interface IUsageLedger
{
    Task RecordAsync(UsageRecord record, CancellationToken cancellationToken);
}

public sealed record UsageRecord(
    string OperationId,
    string TaskAlias,
    string ModelId,
    long InputTokens,
    long OutputTokens,
    long ThinkingTokens,
    string UsageMetadataJson);
