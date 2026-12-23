using InterviewCoach.Api.Security;
using InterviewCoach.Application.Explainer;
using InterviewCoach.Infrastructure.Explainer;

namespace InterviewCoach.Api.Endpoints;

public static class ExplainerEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/explainer").RequireAuthorization();
        group.MapPost("/study-lessons/{lessonId:guid}", ExplainLesson)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/study-reference-docs/{referenceId:guid}", ExplainReference)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/prep-bank/{profileKey}/{questionId}", ExplainPrepBank)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/interviews/{interviewId:guid}/report-items", ExplainReportItem)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    private static async Task<IResult> ExplainLesson(
        Guid lessonId,
        ExplainerRequestInput? input,
        HttpContext context,
        ExplainerService service,
        CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        return DocumentResults.ToHttp(
            await service.ExplainLessonAsync(lessonId, input, cancellationToken),
            view => Results.Ok(view));
    }

    private static async Task<IResult> ExplainReference(
        Guid referenceId,
        ExplainerRequestInput? input,
        HttpContext context,
        ExplainerService service,
        CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        return DocumentResults.ToHttp(
            await service.ExplainReferenceAsync(referenceId, input, cancellationToken),
            view => Results.Ok(view));
    }

    private static async Task<IResult> ExplainPrepBank(
        string profileKey,
        string questionId,
        ExplainerRequestInput? input,
        HttpContext context,
        ExplainerService service,
        CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        return DocumentResults.ToHttp(
            await service.ExplainPrepBankAsync(profileKey, questionId, input, cancellationToken),
            view => Results.Ok(view));
    }

    private static async Task<IResult> ExplainReportItem(
        Guid interviewId,
        ReportExplainerRequestInput? input,
        HttpContext context,
        ExplainerService service,
        CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        return DocumentResults.ToHttp(
            await service.ExplainReportItemAsync(interviewId, input, cancellationToken),
            view => Results.Ok(view));
    }
}
