using InterviewCoach.Application.Auth;
using InterviewCoach.Application.Onboarding;
using InterviewCoach.Application.Settings;
using InterviewCoach.Domain.Settings;
using InterviewCoach.Domain.Users;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Users;

public sealed class OnboardingService(
    AppDbContext db,
    ICurrentUser currentUser,
    SettingsService settings,
    TimeProvider clock)
{
    public async Task<OnboardingView> GetAsync(CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var user = await db.Users.FirstAsync(row => row.Id == userId, ct);
        var profile = await db.DeveloperProfiles.FirstAsync(ct);
        var selections = await (
            from selection in db.UserCareerProfiles
            join careerProfile in db.CareerProfiles on selection.CareerProfileId equals careerProfile.Id
            orderby careerProfile.DisplayName, careerProfile.ProfileKey
            select new { careerProfile.ProfileKey, selection.IsPrimary })
            .ToListAsync(ct);
        var key = await db.UserGeminiApiKeys.FirstOrDefaultAsync(ct);
        var metadata = GeminiKeyMetadataPolicy.Build(user, key);
        var consentState = await settings.GetStateAsync(ct);

        var profileComplete = !string.IsNullOrWhiteSpace(profile.DisplayName)
            && !string.IsNullOrWhiteSpace(profile.CurrentRole);
        var selectedKeys = selections.Select(row => row.ProfileKey).ToList();
        var primaryKey = selections.FirstOrDefault(row => row.IsPrimary)?.ProfileKey;
        var selectionsComplete = selectedKeys.Count > 0 && primaryKey is not null;
        var keyComplete = metadata.Source == GeminiKeySources.Personal
            || metadata.Source == GeminiKeySources.AppManaged
            || user.LimitedModeAcknowledgedAt is not null;
        var consentComplete = consentState == AiConsentState.Current;

        var steps = new OnboardingStepsView(
            new ProfileStepView(profileComplete),
            new CareerProfilesStepView(selectionsComplete, selectedKeys, primaryKey),
            new GeminiKeyStepView(keyComplete, metadata.State, metadata.Source, user.LimitedModeAcknowledgedAt is not null),
            new ConsentStepView(consentComplete, consentState, settings.CurrentVersion));

        var currentStep = !profileComplete ? OnboardingSteps.Profile
            : !selectionsComplete ? OnboardingSteps.CareerProfiles
            : !keyComplete ? OnboardingSteps.GeminiKey
            : !consentComplete ? OnboardingSteps.Consent
            : null;
        return new OnboardingView(user.OnboardingCompletedAt, currentStep, steps);
    }

    public async Task<OnboardingView> SyncCompletionAsync(CancellationToken ct)
    {
        var view = await GetAsync(ct);
        if (view.CompletedAt is null && view.CurrentStep is null)
        {
            var userId = currentUser.RequireUserId();
            var user = await db.Users.FirstAsync(row => row.Id == userId, ct);
            var now = clock.GetUtcNow();
            user.OnboardingCompletedAt = now;
            user.UpdatedAt = now;
            await db.SaveChangesAsync(ct);
            view = view with { CompletedAt = now };
        }

        return view;
    }

    public async Task<OnboardingView> AcknowledgeLimitedModeAsync(CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var user = await db.Users.FirstAsync(row => row.Id == userId, ct);
        var now = clock.GetUtcNow();
        user.LimitedModeAcknowledgedAt = now;
        user.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        return await SyncCompletionAsync(ct);
    }

    public async Task<bool> IsGateOpenAsync(CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        return await db.Users.AnyAsync(
            row => row.Id == userId && row.OnboardingCompletedAt != null,
            ct);
    }

    public async Task<OnboardingSummary> GetSummaryAsync(CancellationToken ct)
    {
        var view = await GetAsync(ct);
        return new OnboardingSummary(view.CompletedAt is not null, view.CurrentStep);
    }

    public async Task<GeminiKeyMetadata> GetKeyMetadataAsync(CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var user = await db.Users.FirstAsync(row => row.Id == userId, ct);
        var key = await db.UserGeminiApiKeys.FirstOrDefaultAsync(ct);
        return GeminiKeyMetadataPolicy.Build(user, key);
    }
}
