using InterviewCoach.Application.Settings;

namespace InterviewCoach.IntegrationTests.Infrastructure;

public sealed class FakeGeminiKeyVerifier : IGeminiKeyVerifier
{
    public GeminiKeyVerification Result { get; set; } = new(GeminiKeyVerificationKind.Valid);

    public List<string> Keys { get; } = [];

    public Task<GeminiKeyVerification> VerifyAsync(string apiKey, CancellationToken ct)
    {
        Keys.Add(apiKey);
        return Task.FromResult(Result);
    }
}
