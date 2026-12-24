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
        cards.MapPut("/{publicId:guid}/follow", Follow).AddEndpointFilter<AntiforgerySetup.Filter>();
        cards.MapDelete("/{publicId:guid}/follow", Unfollow).AddEndpointFilter<AntiforgerySetup.Filter>();
        cards.MapPut("/{publicId:guid}/block", Block).AddEndpointFilter<AntiforgerySetup.Filter>();
        cards.MapDelete("/{publicId:guid}/block", Unblock).AddEndpointFilter<AntiforgerySetup.Filter>();
        cards.MapPost("/{publicId:guid}/kudos", SendKudos).AddEndpointFilter<AntiforgerySetup.Filter>();
        cards.MapDelete("/{publicId:guid}/kudos", TakeBackKudos).AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    private static async Task<IResult> Follow(
        Guid publicId, SocialService service, CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(await service.FollowAsync(publicId, cancellationToken), _ => Results.NoContent());

    private static async Task<IResult> Unfollow(
        Guid publicId, SocialService service, CancellationToken cancellationToken)
    {
        await service.UnfollowAsync(publicId, cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> Block(
        Guid publicId, SocialService service, CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(await service.BlockAsync(publicId, cancellationToken), _ => Results.NoContent());

    private static async Task<IResult> Unblock(
        Guid publicId, SocialService service, CancellationToken cancellationToken)
    {
        await service.UnblockAsync(publicId, cancellationToken);
        return Results.NoContent();
    }

    internal static RouteGroupBuilder Group(IEndpointRouteBuilder app, string prefix)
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
        var filter = request.Query.TryGetValue("filter", out var filters) ? filters.ToString() : "all";
        if (request.Query.Keys.Any(key => key is not ("window" or "level" or "filter"))
            || filter is not ("all" or "following")
            || window is not ("week" or "all")
            || level is not ("all" or "junior" or "mid" or "senior" or "architect"))
        {
            return InvalidView();
        }

        return DocumentResults.ToHttp(
            await service.BoardAsync(profileKey, window, level, filter, cancellationToken),
            view => Results.Ok(view));
    }

    private static async Task<IResult> SendKudos(
        Guid publicId, HttpRequest request, SocialService service, CancellationToken cancellationToken) =>
        ProfileOf(request) is not { } profileKey
            ? InvalidView()
            : DocumentResults.ToHttp(
                await service.SendKudosAsync(publicId, profileKey, cancellationToken), _ => Results.NoContent());

    private static async Task<IResult> TakeBackKudos(
        Guid publicId, HttpRequest request, SocialService service, CancellationToken cancellationToken)
    {
        if (ProfileOf(request) is not { } profileKey)
        {
            return InvalidView();
        }

        await service.TakeBackKudosAsync(publicId, profileKey, cancellationToken);
        return Results.NoContent();
    }

    /// <summary>The profile key, or null when the query is not exactly one profile.</summary>
    private static string? ProfileOf(HttpRequest request) =>
        request.Query.Keys.All(key => key == "profile") && request.Query["profile"] is [{ Length: > 0 } key]
            ? key
            : null;

    private static IResult InvalidView() =>
        ProblemMapping.Problem(400, "INVALID_QUERY", "This leaderboard view does not exist. Reload the page.");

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
