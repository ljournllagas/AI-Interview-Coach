using System.Text.Json;
using InterviewCoach.Api.Security;
using InterviewCoach.Application.Settings;
using InterviewCoach.Infrastructure.Settings;

namespace InterviewCoach.Api.Endpoints;

public static class SettingsEndpoints
{
    private static readonly HashSet<string> Themes = ["light", "dark", "system"];

    private static readonly HashSet<int> Durations = [15, 30, 45, 60, 90, 120];

    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/settings").RequireAuthorization();

        group.MapGet("", async (SettingsService settings, CancellationToken cancellationToken) =>
            Results.Ok(await settings.GetViewAsync(cancellationToken)));

        group.MapPut("", Update)
            .AddEndpointFilter<AntiforgerySetup.Filter>();

        group.MapPost("/consent", AcceptConsent)
            .AddEndpointFilter<AntiforgerySetup.Filter>();

        group.MapDelete("/consent", WithdrawConsent)
            .AddEndpointFilter<AntiforgerySetup.Filter>();

        group.MapPost("/voice-consent", AcceptVoiceConsent)
            .AddEndpointFilter<AntiforgerySetup.Filter>();

        group.MapDelete("/voice-consent", WithdrawVoiceConsent)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    // The raw JsonElement keeps "field absent" and "field explicitly null" apart.
    private static async Task<IResult> Update(
        JsonElement body,
        SettingsService settings,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();

        if (body.ValueKind != JsonValueKind.Object)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["body"] = ["Send a JSON object."],
            });
        }

        if (body.TryGetProperty("theme", out var theme)
            && (ReadText(theme) is not { } themeValue || !Themes.Contains(themeValue)))
        {
            errors["theme"] = ["Theme must be light, dark or system."];
        }

        if (body.TryGetProperty("monthlyBudgetPhp", out var budget)
            && (budget.ValueKind != JsonValueKind.Number
                || !budget.TryGetDecimal(out var amount)
                || amount is < 500m or > 1000m))
        {
            errors["monthlyBudgetPhp"] = ["Choose a budget between 500 and 1,000."];
        }

        if (body.TryGetProperty("defaultDurationMinutes", out var duration)
            && (duration.ValueKind != JsonValueKind.Number
                || !duration.TryGetInt32(out var minutes)
                || !Durations.Contains(minutes)))
        {
            errors["defaultDurationMinutes"] = ["Choose a duration."];
        }

        if (body.TryGetProperty("tourSeen", out var tourSeen) && tourSeen.ValueKind != JsonValueKind.True)
        {
            errors["tourSeen"] = ["Send true to mark the tour as seen."];
        }

        if (body.TryGetProperty("whatsNewSeenId", out var whatsNewSeenId)
            && (ReadText(whatsNewSeenId) is not { } updateId || !IsUpdateId(updateId)))
        {
            errors["whatsNewSeenId"] = ["Send an update id of 1 to 40 lowercase letters, digits or hyphens."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        return Results.Ok(await settings.UpdateAsync(body, cancellationToken));
    }

    /// <summary>The string value, or null for another JSON type or an invalid escape such as "\ud800".</summary>
    private static string? ReadText(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String) return null;

        try
        {
            return value.GetString();
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static bool IsUpdateId(string value) =>
        value.Length is >= 1 and <= 40
        && value.All(character => char.IsAsciiLetterLower(character) || char.IsAsciiDigit(character) || character == '-');

    private static async Task<IResult> AcceptConsent(
        ConsentAcceptance acceptance,
        SettingsService settings,
        InterviewCoach.Infrastructure.Users.OnboardingService onboarding,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(acceptance.Version)
            || !await settings.AcceptAsync(acceptance.Version, cancellationToken))
        {
            return TypedResults.Problem(
                title: "Consent version mismatch",
                detail: "The privacy notice was updated.",
                statusCode: StatusCodes.Status409Conflict,
                extensions: new Dictionary<string, object?>
                {
                    ["code"] = "CONSENT_VERSION_MISMATCH",
                });
        }

        await onboarding.SyncCompletionAsync(cancellationToken);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> AcceptVoiceConsent(
        ConsentAcceptance acceptance,
        SettingsService settings,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(acceptance.Version)
            || !await settings.AcceptVoiceAsync(acceptance.Version, cancellationToken))
        {
            return TypedResults.Problem(
                title: "Consent version mismatch",
                detail: "The privacy notice was updated.",
                statusCode: StatusCodes.Status409Conflict,
                extensions: new Dictionary<string, object?>
                {
                    ["code"] = "CONSENT_VERSION_MISMATCH",
                });
        }

        return TypedResults.NoContent();
    }

    private static async Task<IResult> WithdrawVoiceConsent(
        SettingsService settings,
        CancellationToken cancellationToken)
    {
        await settings.WithdrawVoiceAsync(cancellationToken);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> WithdrawConsent(
        SettingsService settings,
        CancellationToken cancellationToken)
    {
        await settings.WithdrawAsync(cancellationToken);
        return TypedResults.NoContent();
    }
}
