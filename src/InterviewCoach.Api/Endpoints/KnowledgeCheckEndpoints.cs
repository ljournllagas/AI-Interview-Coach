using InterviewCoach.Api.Errors;
using InterviewCoach.Api.Security;
using InterviewCoach.Application.KnowledgeChecks;
using InterviewCoach.Infrastructure.KnowledgeChecks;

namespace InterviewCoach.Api.Endpoints;

public static class KnowledgeCheckEndpoints
{
    private const string Path = "/api/v1/knowledge-checks";
    private const string AttemptPath = "/api/v1/knowledge-check-attempts";

    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(Path).RequireAuthorization();
        group.AddEndpointFilter(NoStore);
        group.MapGet("/{profileKey}", Status);
        group.MapPost("/{profileKey}/attempts", Start).AddEndpointFilter<AntiforgerySetup.Filter>();

        var attempts = app.MapGroup(AttemptPath).RequireAuthorization();
        attempts.AddEndpointFilter(NoStore);
        attempts.MapGet("/{id:guid}", Get);
        attempts.MapPut("/{id:guid}/answers/{questionId}", Save).AddEndpointFilter<AntiforgerySetup.Filter>();
        attempts.MapPost("/{id:guid}/submit", Submit).AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    private static async ValueTask<object?> NoStore(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        return await next(context);
    }

    private static async Task<IResult> Status(
        string profileKey,
        KnowledgeCheckService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.GetStatusAsync(profileKey, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> Get(
        Guid id,
        KnowledgeCheckService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(await service.GetAsync(id, cancellationToken), view => Results.Ok(view));

    private static async Task<IResult> Save(
        Guid id,
        string questionId,
        KnowledgeAnswerInput? input,
        KnowledgeCheckService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.SaveAsync(id, questionId, input, cancellationToken),
            _ => Results.NoContent());

    private static async Task<IResult> Submit(
        Guid id,
        KnowledgeSubmitInput? input,
        KnowledgeCheckService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(await service.SubmitAsync(id, input, cancellationToken), view => Results.Ok(view));

    private static async Task<IResult> Start(
        string profileKey,
        KnowledgeCheckService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.StartAsync(profileKey, cancellationToken),
            start => start switch
            {
                { NextAttemptAt: { } at } => ProblemMapping.Problem(
                    KnowledgeCheckErrors.Wait.Status,
                    KnowledgeCheckErrors.Wait.Code,
                    KnowledgeCheckErrors.Wait.Detail,
                    new Dictionary<string, object?> { ["nextAttemptAt"] = at }),
                { IsNew: true } => Results.Created($"{AttemptPath}/{start.Attempt!.Id}", start.Attempt),
                _ => Results.Ok(start.Attempt),
            });
}
