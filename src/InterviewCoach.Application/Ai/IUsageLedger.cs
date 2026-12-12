namespace InterviewCoach.Application.Ai;

public interface IUsageLedger
{
    Task RecordAsync(UsageRecord record, CancellationToken cancellationToken);

    Task<Guid> ReserveAsync(ReservationWrite reservation, CancellationToken cancellationToken);

    Task ReleaseAsync(Guid entryId, decimal actualPhp, CancellationToken cancellationToken);

    Task ReReserveAsync(ReservationWrite reservation, CancellationToken cancellationToken);

    Task ReconcileAsync(Guid entryId, decimal actualPhp, CancellationToken cancellationToken);
}

public sealed record UsageRecord(
    string OperationId,
    string TaskAlias,
    string ModelId,
    long InputTokens,
    long OutputTokens,
    long ThinkingTokens,
    string UsageMetadataJson);

public sealed record ReservationWrite(
    Guid EntryId,
    string OperationId,
    string ModelId,
    decimal EstimatedPhp,
    decimal EstimatedUsd,
    decimal FxPhpPerUsd,
    string RateCardVersion,
    string UsageMetadataJson);
