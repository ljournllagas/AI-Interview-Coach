using InterviewCoach.Api.Security;
using InterviewCoach.Application.Certificates;
using InterviewCoach.Infrastructure.Certificates;
using InterviewCoach.Infrastructure.Deletion;

namespace InterviewCoach.Api.Endpoints;

public static class CertificateEndpoints
{
    private const string Path = "/api/v1/certificates";

    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(Path).RequireAuthorization();
        group.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return await next(context);
        });
        group.MapGet("", List);
        group.MapPost("", Create).AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapGet("/{id:guid}", Get);
        group.MapPut("/{id:guid}/name", Rename).AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapDelete("/{id:guid}", Delete)
            .AddEndpointFilter<AntiforgerySetup.Filter>()
            .AddEndpointFilter<RecentSignIn.Filter>();
    }

    private static async Task<IResult> List(
        string? careerProfileKey,
        CertificateService service,
        CancellationToken cancellationToken) =>
        Results.Ok(await service.ListAsync(careerProfileKey, cancellationToken));

    private static async Task<IResult> Create(
        CreateCertificateInput? input,
        CertificateService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.CreateAsync(input, cancellationToken),
            created => created.IsNew
                ? Results.Created($"{Path}/{created.Certificate.Id}", created.Certificate)
                : Results.Ok(created.Certificate));

    private static async Task<IResult> Get(
        Guid id,
        CertificateService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(await service.GetAsync(id, cancellationToken), view => Results.Ok(view));

    private static async Task<IResult> Rename(
        Guid id,
        CertificateNameInput? input,
        CertificateService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(await service.RenameAsync(id, input, cancellationToken), view => Results.Ok(view));

    private static async Task<IResult> Delete(
        Guid id,
        DeletionService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(await service.DeleteCertificateAsync(id, cancellationToken), _ => Results.NoContent());
}
