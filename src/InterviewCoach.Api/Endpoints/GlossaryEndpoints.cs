using InterviewCoach.Infrastructure.Glossary;

namespace InterviewCoach.Api.Endpoints;

public static class GlossaryEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/glossary").RequireAuthorization();
        group.MapGet("", async (
            HttpContext context,
            GlossaryQueries queries,
            CancellationToken cancellationToken) =>
        {
            var views = await queries.ListAsync(cancellationToken);
            context.Response.Headers.CacheControl = "no-store";
            return Results.Ok(views);
        });
    }
}
