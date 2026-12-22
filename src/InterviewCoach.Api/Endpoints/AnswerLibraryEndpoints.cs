using InterviewCoach.Infrastructure.AnswerLibrary;

namespace InterviewCoach.Api.Endpoints;

public static class AnswerLibraryEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/answer-library").RequireAuthorization();
        group.MapGet("", Read);
    }

    private static async Task<IResult> Read(
        HttpContext context,
        AnswerLibraryService service,
        CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await service.ReadAsync(cancellationToken));
    }
}
