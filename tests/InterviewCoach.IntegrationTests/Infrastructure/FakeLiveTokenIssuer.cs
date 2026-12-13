using InterviewCoach.Application.Ai;

namespace InterviewCoach.IntegrationTests.Infrastructure;

public sealed class FakeLiveTokenIssuer : ILiveTokenIssuer
{
    public List<LiveTokenRequest> Requests { get; } = [];

    public Exception? Fail { get; set; }

    public Task<LiveToken> IssueAsync(LiveTokenRequest request, CancellationToken ct)
    {
        Requests.Add(request);
        if (Fail is not null)
        {
            throw Fail;
        }

        var now = DateTimeOffset.UtcNow;
        return Task.FromResult(new LiveToken("test-live-token", request.ModelId, now.AddMinutes(30), now.AddMinutes(5)));
    }
}
