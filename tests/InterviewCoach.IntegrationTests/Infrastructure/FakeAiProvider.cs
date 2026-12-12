using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Interviews;

namespace InterviewCoach.IntegrationTests.Infrastructure;

public sealed class FakeAiProvider : IGenerativeAIProvider
{
    public List<StructuredRequest> Calls { get; } = [];

    public int CallCount
    {
        get
        {
            lock (Calls)
            {
                return Calls.Count;
            }
        }
    }

    public Func<StructuredRequest, object>? Respond { get; set; }

    public AiException? Fail { get; set; }

    // Per-operation overrides keyed by the operation segment of the id: turn, eval or report.
    public Dictionary<string, Func<StructuredRequest, object>> RespondByOperation { get; } =
        new(StringComparer.Ordinal);

    public Dictionary<string, AiException> FailByOperation { get; } = new(StringComparer.Ordinal);

    public Task<StructuredResult<T>> GenerateStructuredAsync<T>(
        StructuredRequest request,
        CancellationToken cancellationToken)
    {
        // Concurrent requests (start races, replay retries, the parallel evaluation) share one fake.
        lock (Calls)
        {
            Calls.Add(request);
        }

        var operation = Operation(request.OperationId);
        if (FailByOperation.TryGetValue(operation, out var failure))
        {
            throw failure;
        }

        if (Fail is not null)
        {
            throw Fail;
        }

        var respond = RespondByOperation.TryGetValue(operation, out var custom)
            ? custom
            : operation == Operations.Eval ? Evaluation : Respond!;

        return Task.FromResult(new StructuredResult<T>((T)respond(request), "test-economy", 1));
    }

    private static string Operation(string operationId)
    {
        var parts = operationId.Split(':');
        return parts.Length > 2 ? parts[2] : string.Empty;
    }

    // A valid evaluation for the seeded profile rubric, for tests that only care about the question call.
    private static object Evaluation(StructuredRequest request) =>
        new EvaluationModel(
            [new EvaluationDimensionModel("technical_accuracy", null, 8m, true, "Evidence from the answer.")],
            [],
            [],
            "A better answer.",
            null);

    public static class Operations
    {
        public const string Turn = "turn";

        public const string Eval = "eval";

        public const string Report = "report";
    }
}
