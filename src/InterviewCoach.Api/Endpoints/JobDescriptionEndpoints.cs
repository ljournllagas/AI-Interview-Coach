using InterviewCoach.Api.Security;
using InterviewCoach.Application.Documents;
using InterviewCoach.Infrastructure.Deletion;
using InterviewCoach.Infrastructure.Documents;

namespace InterviewCoach.Api.Endpoints;

public static class JobDescriptionEndpoints
{
    private static readonly Dictionary<string, string[]> InvalidStatusErrors = new()
    {
        ["status"] = ["Use active or archived."],
    };

    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/job-descriptions").RequireAuthorization();

        group.MapGet("", List);
        group.MapPost("", Create)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapGet("/{id:guid}", Get);
        group.MapPut("/{id:guid}", Update)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPut("/{id:guid}/versions/{versionId:guid}/analysis", SaveAnalysis)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/analyze", Analyze)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/archive", Archive)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/restore", Restore)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapDelete("/{id:guid}", Delete)
            .AddEndpointFilter<AntiforgerySetup.Filter>()
            .AddEndpointFilter<RecentSignIn.Filter>();
    }

    private static async Task<IResult> Delete(
        Guid id,
        DeletionService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.DeleteJobDescriptionAsync(id, cancellationToken),
            _ => Results.NoContent());

    private static async Task<IResult> List(
        string? status,
        JobDescriptionService service,
        CancellationToken cancellationToken)
    {
        var filter = string.IsNullOrEmpty(status) ? "active" : status;
        if (filter is not ("active" or "archived"))
        {
            return TypedResults.ValidationProblem(InvalidStatusErrors);
        }

        return Results.Ok(await service.ListAsync(filter, cancellationToken));
    }

    private static async Task<IResult> Create(
        CreateJobDescriptionInput input,
        JobDescriptionService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.CreateAsync(input, cancellationToken),
            detail => TypedResults.Created($"/api/v1/job-descriptions/{detail.Id}", detail));

    private static async Task<IResult> Get(
        Guid id,
        JobDescriptionService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.GetAsync(id, cancellationToken),
            detail => Results.Ok(detail));

    private static async Task<IResult> Update(
        Guid id,
        UpdateJobDescriptionInput input,
        JobDescriptionService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.UpdateAsync(id, input, cancellationToken),
            detail => Results.Ok(detail));

    private static async Task<IResult> SaveAnalysis(
        Guid id,
        Guid versionId,
        System.Text.Json.JsonElement analysis,
        JobDescriptionService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.SaveAnalysisAsync(id, versionId, analysis, cancellationToken),
            detail => Results.Ok(detail));

    private static async Task<IResult> Analyze(
        Guid id,
        AnalyzeInput input,
        JobDescriptionService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.AnalyzeAsync(id, input.Force, cancellationToken),
            detail => Results.Ok(detail));

    private static Task<IResult> Archive(
        Guid id,
        JobDescriptionService service,
        CancellationToken cancellationToken) =>
        SetStatus(id, "archived", service, cancellationToken);

    private static Task<IResult> Restore(
        Guid id,
        JobDescriptionService service,
        CancellationToken cancellationToken) =>
        SetStatus(id, "active", service, cancellationToken);

    private static async Task<IResult> SetStatus(
        Guid id,
        string status,
        JobDescriptionService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.SetStatusAsync(id, status, cancellationToken),
            detail => Results.Ok(detail));
}
