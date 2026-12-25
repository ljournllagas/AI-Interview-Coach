using InterviewCoach.Api.Security;
using InterviewCoach.Application.Drills;
using InterviewCoach.Infrastructure.Drills;

namespace InterviewCoach.Api.Endpoints;

public static class InterviewDrillProgressEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/interview-drill-progress").RequireAuthorization();
        group.MapGet("", List);
        group.MapGet("/drafts", ListDrafts);
        group.MapPut("/{profileKey}/{drillId}/draft", SaveDraft).AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPut("/{profileKey}/{drillId}", Upsert).AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapDelete("/{profileKey}", ResetProfile).AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    private static async Task<IResult> List(
        InterviewDrillProgressService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.ListAsync(cancellationToken),
            views => Results.Ok(views));

    private static async Task<IResult> Upsert(
        string profileKey,
        string drillId,
        InterviewDrillProgressInput? input,
        InterviewDrillProgressService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.UpsertAsync(profileKey, drillId, input, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> ListDrafts(
        InterviewDrillProgressService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.ListDraftsAsync(cancellationToken),
            views => Results.Ok(views));

    private static async Task<IResult> SaveDraft(
        string profileKey,
        string drillId,
        InterviewDrillDraftInput? input,
        InterviewDrillProgressService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.SaveDraftAsync(profileKey, drillId, input, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> ResetProfile(
        string profileKey,
        InterviewDrillProgressService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.ResetProfileAsync(profileKey, cancellationToken),
            _ => Results.NoContent());
}
