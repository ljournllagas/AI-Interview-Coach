using InterviewCoach.Api.Security;
using InterviewCoach.Application.Settings;
using InterviewCoach.Infrastructure.Settings;

namespace InterviewCoach.Api.Endpoints;

public static class SettingsEndpoints
{
    private static readonly HashSet<string> Themes = ["light", "dark", "system"];

    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/settings").RequireAuthorization();

        group.MapGet("", async (SettingsService settings, CancellationToken cancellationToken) =>
            Results.Ok(await settings.GetViewAsync(cancellationToken)));

        group.MapPut("", UpdateTheme)
            .AddEndpointFilter<AntiforgerySetup.Filter>();

        group.MapPost("/consent", AcceptConsent)
            .AddEndpointFilter<AntiforgerySetup.Filter>();

        group.MapDelete("/consent", WithdrawConsent)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    private static async Task<IResult> UpdateTheme(
        ThemeUpdate update,
        SettingsService settings,
        CancellationToken cancellationToken)
    {
        if (update.Theme is not { } theme || !Themes.Contains(theme))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["theme"] = ["Theme must be light, dark or system."],
            });
        }

        return Results.Ok(await settings.SetThemeAsync(theme, cancellationToken));
    }

    private static async Task<IResult> AcceptConsent(
        ConsentAcceptance acceptance,
        SettingsService settings,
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
