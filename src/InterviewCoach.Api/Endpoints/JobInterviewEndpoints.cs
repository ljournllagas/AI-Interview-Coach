using InterviewCoach.Api.Security;
using InterviewCoach.Application.Progress;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.Infrastructure.Progress;

namespace InterviewCoach.Api.Endpoints;

public static class JobInterviewEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/job-interviews").RequireAuthorization();
        group.MapGet("", async (JobInterviewService service, CancellationToken cancellationToken) =>
            Results.Ok(await service.ListAsync(cancellationToken)));
        group.MapGet("/{id:guid}/plan", async (
            Guid id, JobInterviewPlanService service, CancellationToken cancellationToken) =>
            DocumentResults.ToHttp(await service.GetAsync(id, cancellationToken), view => Results.Ok(view)));
        group.MapGet("/{id:guid}/record", async (
            Guid id, JobInterviewRecordService service, CancellationToken cancellationToken) =>
            DocumentResults.ToHttp(await service.ReadAsync(id, cancellationToken), view => Results.Ok(view)));
        group.MapPut("/{id:guid}/record", SaveRecord).AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/questions/{questionId:guid}/practice-drills", CreateDrill)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("", Create).AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPut("/{id:guid}", Update).AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapDelete("/{id:guid}", Delete).AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    private static async Task<IResult> Create(
        JobInterviewInput input, JobInterviewService service, CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.CreateAsync(input, cancellationToken),
            view => Results.Created($"/api/v1/job-interviews/{view.Id}", view));

    private static async Task<IResult> Update(
        Guid id, JobInterviewInput input, JobInterviewService service, CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(await service.UpdateAsync(id, input, cancellationToken), view => Results.Ok(view));

    private static async Task<IResult> SaveRecord(
        Guid id, JobInterviewRecordInput input, JobInterviewRecordService service, CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(await service.SaveAsync(id, input, cancellationToken), view => Results.Ok(view));

    private static async Task<IResult> CreateDrill(
        Guid id, Guid questionId, PracticeDrillService service, CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.CreateFromRealQuestionAsync(id, questionId, cancellationToken),
            view => Results.Created($"/api/v1/practice-drills/{view.Id}", view));

    private static async Task<IResult> Delete(
        Guid id, JobInterviewService service, CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(await service.DeleteAsync(id, cancellationToken), _ => Results.NoContent());
}
