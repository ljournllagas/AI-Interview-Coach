using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Search;
using InterviewCoach.Infrastructure.Search;

namespace InterviewCoach.Api.Endpoints;

public static class SearchEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var search = app.MapGroup("/api/v1/search").RequireAuthorization();
        search.MapGet("", Search);
    }

    private static async Task<IResult> Search(
        HttpContext context,
        SearchService service,
        CancellationToken cancellationToken)
    {
        var outcome = await service.SearchAsync(context.Request.QueryString.Value, cancellationToken);
        if (outcome is DocumentOutcome<SearchView>.Ok)
        {
            context.Response.Headers.CacheControl = "no-store";
        }

        return DocumentResults.ToHttp(outcome, view => Results.Ok(view));
    }
}
