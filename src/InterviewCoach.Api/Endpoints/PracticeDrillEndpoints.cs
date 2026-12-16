using InterviewCoach.Api.Security;
using InterviewCoach.Application.Documents;
using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.Api.Endpoints;

public static class PracticeDrillEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var interviews = app.MapGroup("/api/v1/interviews").RequireAuthorization();
        interviews.MapPost("/{id:guid}/turns/{turnId:guid}/practice-drills", Create)
            .AddEndpointFilter<AntiforgerySetup.Filter>();

        var drills = app.MapGroup("/api/v1/practice-drills").RequireAuthorization();
        drills.MapGet("/{id:guid}", Read);
    }

    private static async Task<IResult> Create(
        Guid id,
        Guid turnId,
        PracticeDrillService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.CreateAsync(id, turnId, cancellationToken),
            view => TypedResults.Created($"/api/v1/practice-drills/{view.Id}", view));

    private static async Task<IResult> Read(
        Guid id,
        PracticeDrillService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.ReadAsync(id, cancellationToken),
            view => Results.Ok(view));
}
