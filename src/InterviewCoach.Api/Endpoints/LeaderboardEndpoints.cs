using InterviewCoach.Api.Errors;
using InterviewCoach.Api.Security;
using InterviewCoach.Application.Leaderboards;
using InterviewCoach.Infrastructure.Leaderboards;

namespace InterviewCoach.Api.Endpoints;

public static class LeaderboardEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = Group(app, "/api/v1/leaderboard");
        group.MapGet("/me", ReadMe);
        group.MapPut("/me", UpdateMe).AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapGet("/me/score-events", ReadScoreEvents);
        Group(app, "/api/v1/leaderboards").MapGet("/{profileKey}", ReadBoard);
        var cards = Group(app, "/api/v1/leaderboard-members");
        cards.MapGet("/{publicId:guid}", ReadCard);
        cards.MapPost("/{publicId:guid}/report", ReportName).AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    private static RouteGroupBuilder Group(IEndpointRouteBuilder app, string prefix)
    {
        var group = app.MapGroup(prefix).RequireAuthorization();
        group.AddEndpointFilter((context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return next(context);
        });
        return group;
    }

    private static async Task<IResult> ReadBoard(
        string profileKey,
        HttpRequest request,
        LeaderboardReadService service,
        CancellationToken cancellationToken)
    {
        // A repeated key reads as "week,all", which is not a valid value.
        var window = request.Query.TryGetValue("window", out var windows) ? windows.ToString() : "week";
        var level = request.Query.TryGetValue("level", out var levels) ? levels.ToString() : "all";
        if (request.Query.Keys.Any(key => key is not ("window" or "level"))
            || window is not ("week" or "all")
            || level is not ("all" or "junior" or "mid" or "senior" or "architect"))
        {
            return ProblemMapping.Problem(400, "INVALID_QUERY", "This leaderboard view does not exist. Reload the page.");
        }

        return DocumentResults.ToHttp(
            await service.BoardAsync(profileKey, window, level, cancellationToken),
            view => Results.Ok(view));
    }

    private static async Task<IResult> ReadCard(
        Guid publicId,
        LeaderboardReadService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(await service.CardAsync(publicId, cancellationToken), view => Results.Ok(view));

    private static async Task<IResult> ReportName(
        Guid publicId,
        NameReportInput input,
        NameReportService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.ReportAsync(publicId, input.Name, cancellationToken),
            _ => Results.NoContent());

    private static async Task<IResult> ReadScoreEvents(
        string? cursor,
        LeaderboardReadService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(await service.ScoreEventsAsync(cursor, cancellationToken), page => Results.Ok(page));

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
