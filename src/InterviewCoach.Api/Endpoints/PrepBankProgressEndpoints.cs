using InterviewCoach.Api.Security;
using InterviewCoach.Application.PrepBank;
using InterviewCoach.Infrastructure.PrepBank;

namespace InterviewCoach.Api.Endpoints;

public static class PrepBankProgressEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/prep-bank-progress").RequireAuthorization();
        group.MapGet("", List);
        group.MapPut("/{profileKey}/{questionId}", Upsert).AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    private static async Task<IResult> List(
        PrepBankProgressService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.ListAsync(cancellationToken),
            views => Results.Ok(views));

    private static async Task<IResult> Upsert(
        string profileKey,
        string questionId,
        PrepBankProgressInput? input,
        PrepBankProgressService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.UpsertAsync(profileKey, questionId, input, cancellationToken),
            view => Results.Ok(view));
}
