namespace InterviewCoach.Application.Settings;

public interface IGeminiKeyVerifier
{
    Task<GeminiKeyVerification> VerifyAsync(string apiKey, CancellationToken ct);
}
