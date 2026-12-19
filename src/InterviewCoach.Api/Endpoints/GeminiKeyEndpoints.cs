using System.Text.Json;
using InterviewCoach.Api.Security;
using InterviewCoach.Infrastructure.Users;

namespace InterviewCoach.Api.Endpoints;

public static class GeminiKeyEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/settings/gemini-key").RequireAuthorization();
        group.MapGet("", Get);
        group.MapPut("", Save).AddEndpointFilter<AntiforgerySetup.Filter>().AddEndpointFilter<GeminiKeyRateLimitFilter>();
        group.MapDelete("", Revoke).AddEndpointFilter<AntiforgerySetup.Filter>().AddEndpointFilter<GeminiKeyRateLimitFilter>();
        group.MapPut("/app-managed", SetAppManaged).AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    private static async Task<IResult> Get(GeminiKeyService service, CancellationToken cancellationToken) =>
        Results.Ok(await service.GetAsync(cancellationToken));

    private static async Task<IResult> Save(
        JsonElement body,
        GeminiKeyService service,
        OnboardingService onboarding,
        CancellationToken cancellationToken)
    {
        var outcome = await service.SaveAsync(body, cancellationToken);
        if (outcome is InterviewCoach.Application.Documents.DocumentOutcome<
                InterviewCoach.Application.Settings.GeminiKeyMetadata>.Ok)
        {
            await onboarding.SyncCompletionAsync(cancellationToken);
        }

        return DocumentResults.ToHttp(outcome, metadata => Results.Ok(metadata));
    }

    private static async Task<IResult> Revoke(
        GeminiKeyService service,
        OnboardingService onboarding,
        CancellationToken cancellationToken)
    {
        var outcome = await service.RevokeAsync(cancellationToken);
        await onboarding.SyncCompletionAsync(cancellationToken);
        return outcome switch
        {
            InterviewCoach.Application.Documents.DocumentOutcome<
                InterviewCoach.Application.Settings.GeminiKeyMetadata>.Ok => Results.NoContent(),
            _ => DocumentResults.ToHttp(outcome, metadata => Results.Ok(metadata)),
        };
    }

    private static async Task<IResult> SetAppManaged(
        JsonElement body,
        GeminiKeyService service,
        OnboardingService onboarding,
        CancellationToken cancellationToken)
    {
        var outcome = await service.SetAppManagedAsync(body, cancellationToken);
        if (outcome is InterviewCoach.Application.Documents.DocumentOutcome<
                InterviewCoach.Application.Settings.GeminiKeyMetadata>.Ok)
        {
            await onboarding.SyncCompletionAsync(cancellationToken);
        }

        return DocumentResults.ToHttp(outcome, metadata => Results.Ok(metadata));
    }
}

