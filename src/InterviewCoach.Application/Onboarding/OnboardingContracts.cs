using InterviewCoach.Domain.Settings;

namespace InterviewCoach.Application.Onboarding;

public static class OnboardingSteps
{
    public const string Profile = "profile";

    public const string CareerProfiles = "career-profiles";

    public const string GeminiKey = "gemini-key";

    public const string Consent = "consent";
}

public sealed record ProfileStepView(bool Complete);

public sealed record CareerProfilesStepView(
    bool Complete,
    IReadOnlyList<string> SelectedProfileKeys,
    string? PrimaryProfileKey);

public sealed record GeminiKeyStepView(
    bool Complete,
    string State,
    string Source,
    bool LimitedModeAcknowledged);

public sealed record ConsentStepView(bool Complete, AiConsentState State, string CurrentVersion);

public sealed record OnboardingStepsView(
    ProfileStepView Profile,
    CareerProfilesStepView CareerProfiles,
    GeminiKeyStepView GeminiKey,
    ConsentStepView Consent);

public sealed record OnboardingView(DateTimeOffset? CompletedAt, string? CurrentStep, OnboardingStepsView Steps);

public sealed record OnboardingSummary(bool Complete, string? CurrentStep);
