using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.DeveloperProfiles;
using InterviewCoach.Infrastructure.Settings;
using Microsoft.AspNetCore.Antiforgery;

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
        CancellationToken cancellationToken)
    {
        var tokens = antiforgery.GetAndStoreTokens(context);
        var profile = await profiles.GetAsync(cancellationToken);
        var state = await settings.GetStateAsync(cancellationToken);
        var voiceState = await settings.GetVoiceStateAsync(cancellationToken);
        var version = configuration["App:Version"];

        return Results.Ok(new
        {
            appVersion = string.IsNullOrWhiteSpace(version) ? "dev" : version,
            profileComplete = !string.IsNullOrWhiteSpace(profile.DisplayName)
                && !string.IsNullOrWhiteSpace(profile.CurrentRole),
            aiConsentState = state,
            consentVersion = settings.CurrentVersion,
            voiceConsentState = voiceState,
            voiceConsentVersion = settings.VoiceCurrentVersion,
            csrfToken = tokens.RequestToken,
            budget = await budget.GetStatusAsync(cancellationToken),
        });
    }
}
