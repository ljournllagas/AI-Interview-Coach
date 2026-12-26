using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;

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

    // Lets a test exercise an unexpected provider/schema fault that is not an AiException.
    public Exception? Unexpected { get; set; }

    // Per-operation overrides keyed by the operation segment of the id: turn, eval or report.
    public Dictionary<string, Func<StructuredRequest, object>> RespondByOperation { get; } =
        new(StringComparer.Ordinal);

    public Dictionary<string, AiException> FailByOperation { get; } = new(StringComparer.Ordinal);

    // Lets a test hold one operation open (for example while a superseding report version is written).
    public Func<string, Task>? BeforeOperation { get; set; }

    public IReadOnlyList<SkillAssessmentModel> DefaultSkillAssessments { get; set; } = [];

    public IReadOnlyList<ReportRecommendationModel> DefaultRecommendations { get; set; } = [];

    public string ModelId { get; set; } = "test-economy";

    public async Task<StructuredResult<T>> GenerateStructuredAsync<T>(
        StructuredRequest request,
        CancellationToken cancellationToken)
    {
        // Concurrent requests (start races, replay retries, the parallel evaluation) share one fake.
        lock (Calls)
        {
            Calls.Add(request);
        }

        var operation = Operation(request.OperationId);
        if (BeforeOperation is not null)
        {
            await BeforeOperation(operation).WaitAsync(cancellationToken);
        }

        if (FailByOperation.TryGetValue(operation, out var failure))
        {
            throw failure;
        }

        if (Unexpected is not null)
        {
            throw Unexpected;
        }

        if (Fail is not null)
        {
            throw Fail;
        }

        var respond = RespondByOperation.TryGetValue(operation, out var custom)
            ? custom
            : operation switch
            {
                Operations.Eval => Evaluation,
                Operations.Report => Report,
                _ => Respond!,
            };

        return new StructuredResult<T>((T)respond(request), ModelId, 1);
    }

    private static string Operation(string operationId)
    {
        // The design check has no colon in its id.
        if (operationId.StartsWith("design-check-", StringComparison.Ordinal))
        {
            return "design-check";
        }

        var parts = operationId.Split(':');
        return parts.Length > 2 ? parts[2] : string.Empty;
    }

    // A valid evaluation for the seeded profile rubric, for tests that only care about the question call.
    private object Evaluation(StructuredRequest request) =>
        new EvaluationModel(
            [new EvaluationDimensionModel("technical_accuracy", null, 8m, true, "Evidence from the answer.")],
            [],
            [],
            "A better answer.",
            null,
            DefaultSkillAssessments);

    // A valid report for the seeded profile rubric; omitted dimensions normalize to unassessed.
    private object Report(StructuredRequest request) =>
        new ReportModel(
            7m,
            InterviewTargetLevels.Mid,
            [
                new ReportDimensionModel(
                    "technical_accuracy",
                    "Technical Accuracy",
                    8m,
                    true,
                    0.35m,
                    "Evidence from the transcript."),
            ],
            ["A strength."],
            ["A weakness."],
            "Practice more.",
            null,
            DefaultRecommendations);

    public static class Operations
    {
        public const string Turn = "turn";

        public const string Eval = "eval";

        public const string Report = "report";
    }
}
