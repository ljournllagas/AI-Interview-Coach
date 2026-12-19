using InterviewCoach.Api.Security;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Users;

namespace InterviewCoach.Api.Endpoints;

public static class CareerProfileSelectionEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/career-profile-selections").RequireAuthorization();
        group.MapGet("", async (CareerProfileSelectionService service, CancellationToken cancellationToken) =>
            Results.Ok(await service.ListAsync(cancellationToken)));
        group.MapPut("", Replace).AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    private static async Task<IResult> Replace(
        System.Text.Json.JsonElement body,
        CareerProfileSelectionService service,
        OnboardingService onboarding,
        CancellationToken cancellationToken)
    {
        var outcome = await service.ReplaceAsync(body, cancellationToken);
        if (outcome is InterviewCoach.Application.Documents.DocumentOutcome<
                InterviewCoach.Application.CareerProfiles.CareerProfileSelectionsView>.Ok)
        {
            await onboarding.SyncCompletionAsync(cancellationToken);
        }

        return DocumentResults.ToHttp(outcome, view => Results.Ok(view));
    }
}
