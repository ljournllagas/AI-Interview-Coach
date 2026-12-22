using InterviewCoach.Api.Security;
using InterviewCoach.Application.Glossary;
using InterviewCoach.Infrastructure.Glossary;

namespace InterviewCoach.Api.Endpoints;

public static class GlossaryProgressEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/glossary-progress").RequireAuthorization();
        group.MapGet("", List);
        group.MapPut("/{termId}", Upsert).AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    private static async Task<IResult> List(
        HttpContext context,
        GlossaryProgressService service,
        CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        return DocumentResults.ToHttp(
            await service.ListAsync(cancellationToken),
            views => Results.Ok(views));
    }

    private static async Task<IResult> Upsert(
        string termId,
        GlossaryProgressInput? input,
        HttpContext context,
        GlossaryProgressService service,
        CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        return DocumentResults.ToHttp(
            await service.UpsertAsync(termId, input, cancellationToken),
            view => Results.Ok(view));
    }
}
