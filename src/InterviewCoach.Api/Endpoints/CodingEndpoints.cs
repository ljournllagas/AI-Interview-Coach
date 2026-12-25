using InterviewCoach.Api.Security;
using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Documents;
using InterviewCoach.Infrastructure.Coding;

namespace InterviewCoach.Api.Endpoints;

public static class CodingEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var challenges = app.MapGroup("/api/v1/coding-challenges").RequireAuthorization();
        challenges.MapGet("", () => Results.Ok(CodingChallengeCatalog.PublicViews));
        challenges.MapGet("/{challengeKey}/solution", ReadSolution);

        var attempts = app.MapGroup("/api/v1/coding-attempts").RequireAuthorization();
        attempts.MapPost("", Create).AddEndpointFilter<AntiforgerySetup.Filter>();
        attempts.MapGet("/history", History);
        attempts.MapGet("/results", ReadResults);
        attempts.MapPut("/{id:guid}/rating", Rate)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        attempts.MapGet("/{id:guid}", Read);
        attempts.MapPost("/{id:guid}/feedback", Feedback)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    private static async Task<IResult> Create(
        CodingAttemptInput input,
        CodingAttemptService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.SubmitAsync(input, cancellationToken),
            view => TypedResults.Created($"/api/v1/coding-attempts/{view.Id}", view));

    private static async Task<IResult> Read(
        Guid id,
        CodingAttemptService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.ReadAsync(id, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> History(
        string? challengeKey,
        CodingAttemptService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.ReadHistoryAsync(challengeKey, cancellationToken),
            views => Results.Ok(views));

    private static async Task<IResult> Rate(
        Guid id,
        CodingRatingInput? input,
        CodingAttemptService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.RateAsync(id, input, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> ReadResults(
        CodingAttemptService service,
        CancellationToken cancellationToken) =>
        Results.Ok(await service.ReadResultsAsync(cancellationToken));

    private static async Task<IResult> ReadSolution(
        string challengeKey,
        CodingAttemptService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.ReadSolutionAsync(challengeKey, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> Feedback(
        Guid id,
        Guid? prepBriefId,
        CodingAttemptService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.AddFeedbackAsync(id, prepBriefId, cancellationToken),
            view => Results.Ok(view));
}
