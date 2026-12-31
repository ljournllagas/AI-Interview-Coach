using InterviewCoach.Api.Security;
using InterviewCoach.Application.Projects;
using InterviewCoach.Infrastructure.Projects;

namespace InterviewCoach.Api.Endpoints;

public static class ProjectEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1").RequireAuthorization();
        group.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return await next(context);
        });
        group.MapGet("/career-profiles/{profileKey}/project", Get);
        group.MapGet("/projects", List);
        group.MapPut("/projects/{projectKey}/checks/{itemId}", SetCheck).AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPut("/projects/{projectKey}/answers/{itemId}", SetAnswer).AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    private static async Task<IResult> Get(
        string profileKey,
        ProjectProgressService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.GetAsync(profileKey, cancellationToken),
            view => Results.Ok(view));

    private static IResult List(ProjectProgressService service) => Results.Ok(service.ListOffered());

    private static async Task<IResult> SetCheck(
        string projectKey,
        string itemId,
        ProjectCheckInput? input,
        ProjectProgressService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.SetCheckAsync(projectKey, itemId, input, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> SetAnswer(
        string projectKey,
        string itemId,
        ProjectAnswerInput? input,
        ProjectProgressService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.SetAnswerAsync(projectKey, itemId, input, cancellationToken),
            view => Results.Ok(view));
}
