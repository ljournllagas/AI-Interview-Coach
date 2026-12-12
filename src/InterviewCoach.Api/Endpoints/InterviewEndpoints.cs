using InterviewCoach.Api.Security;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.Api.Endpoints;

public static class InterviewEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/interviews").RequireAuthorization();

        group.MapGet("", List);
        group.MapPost("", Create)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapGet("/{id:guid}", Get);
        group.MapPost("/{id:guid}/pause", Pause)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/resume", Resume)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/complete", Complete)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/abandon", Abandon)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/heartbeat", Heartbeat)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    private static async Task<IResult> List(InterviewService service, CancellationToken cancellationToken) =>
        Results.Ok(await service.ListAsync(cancellationToken));

    private static async Task<IResult> Create(
        CreateInterviewInput input,
        InterviewService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.CreateAsync(input, cancellationToken),
            envelope => TypedResults.Created($"/api/v1/interviews/{envelope.Interview.Id}", envelope));

    private static async Task<IResult> Get(
        Guid id,
        InterviewService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.GetAsync(id, cancellationToken),
            detail => Results.Ok(detail));

    private static async Task<IResult> Pause(
        Guid id,
        InterviewService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.PauseAsync(id, cancellationToken),
            envelope => Results.Ok(envelope));

    private static async Task<IResult> Resume(
        Guid id,
        InterviewService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.ResumeAsync(id, cancellationToken),
            envelope => Results.Ok(envelope));

    private static async Task<IResult> Complete(
        Guid id,
        InterviewService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.CompleteAsync(id, cancellationToken),
            envelope => Results.Ok(envelope));

    private static async Task<IResult> Abandon(
        Guid id,
        InterviewService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.AbandonAsync(id, cancellationToken),
            envelope => Results.Ok(envelope));

    private static async Task<IResult> Heartbeat(
        Guid id,
        InterviewService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.HeartbeatAsync(id, cancellationToken),
            result => result.Ended ? Results.Ok(result.Envelope) : Results.NoContent());
}
