using System.Text;
using InterviewCoach.Api.Security;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.PrepBriefs;
using InterviewCoach.Infrastructure.PrepBriefs;

namespace InterviewCoach.Api.Endpoints;

public static class PrepBriefEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var briefs = app.MapGroup("/api/v1/prep-briefs").RequireAuthorization();
        briefs.MapGet("/{id:guid}", Read);

        var jobs = app.MapGroup("/api/v1/job-descriptions").RequireAuthorization();
        jobs.MapPost("/{id:guid}/prep-briefs", Create)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        jobs.MapGet("/{id:guid}/prep-brief", ReadLatest);
    }

    private static async Task<IResult> Create(
        Guid id,
        PrepBriefInput input,
        PrepBriefService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.GenerateAsync(id, input, cancellationToken),
            view => TypedResults.Created($"/api/v1/prep-briefs/{view.Id}", view));

    private static async Task<IResult> Read(
        Guid id,
        PrepBriefService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.ReadAsync(id, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> ReadLatest(
        Guid id,
        string? careerProfileKey,
        Guid? resumeVersionId,
        bool? optional,
        PrepBriefService service,
        CancellationToken cancellationToken)
    {
        var outcome = await service.ReadLatestAsync(id, careerProfileKey, resumeVersionId, cancellationToken);
        if (optional is true
            && outcome is DocumentOutcome<PrepBriefView>.Failed { Status: StatusCodes.Status404NotFound } failed
            && failed.Code == PrepBriefErrors.NotFound.Code)
        {
            return Results.Text("null", "application/json", Encoding.UTF8, StatusCodes.Status200OK);
        }

        return DocumentResults.ToHttp(outcome, view => Results.Ok(view));
    }
}
