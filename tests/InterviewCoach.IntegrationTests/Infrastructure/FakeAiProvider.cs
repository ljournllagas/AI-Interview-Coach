using InterviewCoach.Application.Ai;

namespace InterviewCoach.IntegrationTests.Infrastructure;

public sealed class FakeAiProvider : IGenerativeAIProvider
{
    public List<StructuredRequest> Calls { get; } = [];

    public int CallCount => Calls.Count;

    public Func<StructuredRequest, object>? Respond { get; set; }

    public AiException? Fail { get; set; }

    public Task<StructuredResult<T>> GenerateStructuredAsync<T>(
        StructuredRequest request,
        CancellationToken cancellationToken)
    {
        Calls.Add(request);

        if (Fail is not null)
        {
            throw Fail;
        }

        return Task.FromResult(new StructuredResult<T>((T)Respond!(request), "test-economy", 1));
    }
}
