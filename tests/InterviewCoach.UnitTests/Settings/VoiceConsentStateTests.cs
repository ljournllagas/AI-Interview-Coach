using InterviewCoach.Domain.Settings;

namespace InterviewCoach.UnitTests.Settings;

public sealed class VoiceConsentStateTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 0, 0, 0, TimeSpan.Zero);
    private const string Current = "2026-12-13";

    [Fact]
    public void Never_when_no_consent_and_not_withdrawn() =>
        Assert.Equal(AiConsentState.Never, AiConsent.Derive(null, null, null, Current));

    [Fact]
    public void Current_when_version_matches() =>
        Assert.Equal(AiConsentState.Current, AiConsent.Derive(Now, Current, null, Current));

    [Fact]
    public void Outdated_when_version_differs() =>
        Assert.Equal(AiConsentState.Outdated, AiConsent.Derive(Now, "2025-01-01", null, Current));

    [Fact]
    public void Withdrawn_when_withdrawn_at_is_set() =>
        Assert.Equal(AiConsentState.Withdrawn, AiConsent.Derive(null, null, Now, Current));

    [Fact]
    public void Withdrawn_wins_even_when_version_is_current() =>
        Assert.Equal(AiConsentState.Withdrawn, AiConsent.Derive(Now, Current, Now, Current));
}
