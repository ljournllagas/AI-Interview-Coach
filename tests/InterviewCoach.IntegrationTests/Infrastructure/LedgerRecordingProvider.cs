using InterviewCoach.Application.Ai;

namespace InterviewCoach.IntegrationTests.Infrastructure;

// Records a reconciled usage row before delegating, so tests can assert ledger spend
// without the real provider. One million input and output tokens is ≈₱39.55 at factory rates.
public sealed class LedgerRecordingProvider(
    IGenerativeAIProvider inner,
    IUsageLedger ledger,
    string modelId) : IGenerativeAIProvider
{
    public async Task<StructuredResult<T>> GenerateStructuredAsync<T>(
        StructuredRequest request,
        CancellationToken cancellationToken)
    {
        await ledger.RecordAsync(
            new UsageRecord(
                $"{request.OperationId}#1",
                request.TaskAlias,
                modelId,
                1_000_000,
                1_000_000,
                0,
                "{}"),
            cancellationToken);

        return await inner.GenerateStructuredAsync<T>(request, cancellationToken);
    }
}
