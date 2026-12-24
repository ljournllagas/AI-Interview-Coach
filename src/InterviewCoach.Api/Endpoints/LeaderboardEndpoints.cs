using InterviewCoach.Api.Security;
using InterviewCoach.Application.Leaderboards;
using InterviewCoach.Infrastructure.Leaderboards;

namespace InterviewCoach.Api.Endpoints;

public static class LeaderboardEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/leaderboard").RequireAuthorization();
        group.AddEndpointFilter((context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return next(context);
        });
        group.MapGet("/me", ReadMe);
        group.MapPut("/me", UpdateMe).AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    private static async Task<IResult> ReadMe(LeaderboardMemberService service, CancellationToken cancellationToken) =>
        Results.Ok(await service.ReadAsync(cancellationToken));

    private static async Task<IResult> UpdateMe(
        LeaderboardMeUpdate input,
        LeaderboardMemberService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.UpdateAsync(input, cancellationToken),
            view => Results.Ok(view));
}
