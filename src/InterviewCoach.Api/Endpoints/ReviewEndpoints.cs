using InterviewCoach.Api.Security;
using InterviewCoach.Application.Progress;
using InterviewCoach.Infrastructure.Progress;

namespace InterviewCoach.Api.Endpoints;

public static class ReviewEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var review = app.MapGroup("/api/v1/review").RequireAuthorization();
        review.MapGet("", Get);
        review.MapPost("/complete", Complete).AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    private static async Task<IResult> Get(
        ReviewQueueService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.GetAsync(cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> Complete(
        ReviewCompletionInput? input,
        ReviewQueueService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.CompleteAsync(input, cancellationToken),
            view => Results.Ok(view));
}
