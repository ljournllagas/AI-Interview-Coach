using InterviewCoach.Infrastructure.DesignProblems;

namespace InterviewCoach.Api.Endpoints;

public static class DesignRoundEndpoints
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
                "/api/v1/design-availability",
                async (DesignRoundService service, CancellationToken cancellationToken) =>
                    Results.Ok(await service.AvailabilityAsync(cancellationToken)))
            .RequireAuthorization();
}
