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

        var attempts = app.MapGroup("/api/v1/coding-attempts").RequireAuthorization();
        attempts.MapPost("", Create).AddEndpointFilter<AntiforgerySetup.Filter>();
        attempts.MapGet("/{id:guid}", Read);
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
}
