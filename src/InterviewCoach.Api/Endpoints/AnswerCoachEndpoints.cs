using InterviewCoach.Api.Security;
using InterviewCoach.Application.AnswerCoach;
using InterviewCoach.Infrastructure.AnswerCoach;

namespace InterviewCoach.Api.Endpoints;

public static class AnswerCoachEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/answer-coach").RequireAuthorization();
        group.MapGet("/evaluations", List);
        group.MapPost("/prep-bank/{profileKey}/{questionId}/evaluations", EvaluatePrepBank)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/interview-drills/{profileKey}/{drillId}/evaluations", EvaluateInterviewDrill)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    private static async Task<IResult> List(
        HttpContext context,
        AnswerCoachService service,
        CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        return DocumentResults.ToHttp(
            await service.ListAsync(cancellationToken),
            views => Results.Ok(views));
    }

    private static async Task<IResult> EvaluatePrepBank(
        string profileKey,
        string questionId,
        AnswerCoachAnswerInput? input,
        HttpContext context,
        AnswerCoachService service,
        CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        return DocumentResults.ToHttp(
            await service.EvaluatePrepBankAsync(profileKey, questionId, input, cancellationToken),
            view => Results.Ok(view));
    }

    private static async Task<IResult> EvaluateInterviewDrill(
        string profileKey,
        string drillId,
        InterviewDrillAnswerCoachInput? input,
        HttpContext context,
        AnswerCoachService service,
        CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        return DocumentResults.ToHttp(
            await service.EvaluateInterviewDrillAsync(profileKey, drillId, input, cancellationToken),
            view => Results.Ok(view));
    }
}
