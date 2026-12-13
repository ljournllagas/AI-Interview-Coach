namespace InterviewCoach.Application.Ai;

public sealed record LiveTokenRequest(Guid InterviewId, string ModelId, string SystemInstruction);

public sealed record LiveToken(string Token, string Model, DateTimeOffset ExpiresAt, DateTimeOffset NewSessionExpiresAt);

public interface ILiveTokenIssuer
{
    Task<LiveToken> IssueAsync(LiveTokenRequest request, CancellationToken ct);
}
