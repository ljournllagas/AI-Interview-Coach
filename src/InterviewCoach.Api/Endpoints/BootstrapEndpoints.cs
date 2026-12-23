using Microsoft.AspNetCore.Antiforgery;
using InterviewCoach.Api.Auth;
using InterviewCoach.Application.Onboarding;
using InterviewCoach.Application.Settings;
using InterviewCoach.Domain.Users;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.DeveloperProfiles;
using InterviewCoach.Infrastructure.Settings;
using InterviewCoach.Infrastructure.Users;

namespace InterviewCoach.Api.Endpoints;

public static class BootstrapEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/bootstrap", Bootstrap).RequireAuthorization();
    }

    private static async Task<IResult> Bootstrap(
        HttpContext context,
        IAntiforgery antiforgery,
        IConfiguration configuration,
        DeveloperProfileService profiles,
        SettingsService settings,
        InterviewBudget budget,
        OnboardingService onboarding,
        CancellationToken cancellationToken)
    {
        var tokens = antiforgery.GetAndStoreTokens(context);
        var profile = await profiles.GetAsync(cancellationToken);
        var state = await settings.GetStateAsync(cancellationToken);
        var voiceState = await settings.GetVoiceStateAsync(cancellationToken);
        var seen = await settings.GetSeenStateAsync(cancellationToken);
        var version = configuration["App:Version"];
        var onboardingView = await onboarding.GetAsync(cancellationToken);
        var metadata = await onboarding.GetKeyMetadataAsync(cancellationToken);
        var hasCredential = (metadata.Source is GeminiKeySources.Personal or GeminiKeySources.AppManaged)
            && metadata.State == GeminiKeyStates.Active;
        var complete = onboardingView.CompletedAt is not null;
        var limitedMode = complete && !hasCredential;
        var aiAvailable = complete && state == InterviewCoach.Domain.Settings.AiConsentState.Current && hasCredential;

        return Results.Ok(new
        {
            appVersion = string.IsNullOrWhiteSpace(version) ? "dev" : version,
            profileComplete = !string.IsNullOrWhiteSpace(profile.DisplayName)
                && !string.IsNullOrWhiteSpace(profile.CurrentRole),
            aiConsentState = state,
            consentVersion = settings.CurrentVersion,
            voiceConsentState = voiceState,
            voiceConsentVersion = settings.VoiceCurrentVersion,
            tourSeen = seen.TourSeen,
            whatsNewSeenId = seen.WhatsNewSeenId,
            accountCreatedAt = seen.AccountCreatedAt,
            csrfToken = tokens.RequestToken,
            budget = await budget.GetStatusAsync(cancellationToken),
            onboarding = new
            {
                complete,
                currentStep = onboardingView.CurrentStep,
            },
            primaryCareerProfileKey = onboardingView.Steps.CareerProfiles.PrimaryProfileKey,
            selectedCareerProfileKeys = onboardingView.Steps.CareerProfiles.SelectedProfileKeys,
            aiAccess = new
            {
                keyState = metadata.State,
                keySource = metadata.Source,
                maskedKey = metadata.MaskedKey,
                tier = metadata.Tier,
                limitedMode,
                aiAvailable,
            },
        });
    }
}
