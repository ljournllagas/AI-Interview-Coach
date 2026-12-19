using InterviewCoach.Api.Security;
using InterviewCoach.Application.Onboarding;
using InterviewCoach.Api.Errors;
using InterviewCoach.Api.Auth;
using InterviewCoach.Infrastructure.Users;

namespace InterviewCoach.Api.Endpoints;

public static class OnboardingEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/onboarding", async (
                OnboardingService onboarding,
                CancellationToken cancellationToken) =>
            Results.Ok(await onboarding.GetAsync(cancellationToken)))
            .RequireAuthorization();

        app.MapPost("/api/v1/onboarding/limited-mode", AcknowledgeLimitedMode)
            .RequireAuthorization()
            .AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    private static async Task<IResult> AcknowledgeLimitedMode(
        System.Text.Json.JsonElement body,
        OnboardingService onboarding,
        CancellationToken cancellationToken)
    {
        if (body.ValueKind != System.Text.Json.JsonValueKind.Object
            || !body.TryGetProperty("acknowledge", out var acknowledge)
            || acknowledge.ValueKind != System.Text.Json.JsonValueKind.True)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["acknowledge"] = ["Send acknowledge: true to continue without an API key."],
            });
        }

        return Results.Ok(await onboarding.AcknowledgeLimitedModeAsync(cancellationToken));
    }
}
