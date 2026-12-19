namespace InterviewCoach.Application.Ai;

public interface IGeminiCredentialProvider
{
    Task<AiCredential> ResolveAsync(CancellationToken ct);

    Task MarkInvalidAsync(AiCredential credential, CancellationToken ct);

    Task RecordTierAsync(AiCredential credential, string tier, CancellationToken ct);
}
