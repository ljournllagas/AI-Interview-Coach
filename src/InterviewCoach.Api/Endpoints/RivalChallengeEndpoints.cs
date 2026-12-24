using InterviewCoach.Api.Security;
using InterviewCoach.Application.Leaderboards;
using InterviewCoach.Infrastructure.Leaderboards;

namespace InterviewCoach.Api.Endpoints;

public static class RivalChallengeEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = LeaderboardEndpoints.Group(app, "/api/v1/rival-challenges");
        group.MapGet("", List);
        group.MapPost("", Send).AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/decline", Decline).AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    private static async Task<IResult> List(RivalChallengeService service, CancellationToken cancellationToken) =>
        Results.Ok(await service.ListAsync(cancellationToken));

    private static async Task<IResult> Send(
        RivalChallengeInput input, RivalChallengeService service, CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(await service.SendAsync(input, cancellationToken), _ => Results.NoContent());

    private static async Task<IResult> Decline(
        Guid id, RivalChallengeService service, CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(await service.DeclineAsync(id, cancellationToken), _ => Results.NoContent());
}
