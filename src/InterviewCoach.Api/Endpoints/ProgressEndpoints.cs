using InterviewCoach.Api.Security;
using InterviewCoach.Application.Progress;
using InterviewCoach.Infrastructure.Progress;

namespace InterviewCoach.Api.Endpoints;

public static class ProgressEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var progress = app.MapGroup("/api/v1/progress").RequireAuthorization();
        progress.MapGet("/overview", Overview);
        progress.MapGet("/skills", Skills);
        progress.MapPut("/skills/{skillId:guid}/manual-level", SetManualLevel)
            .AddEndpointFilter<AntiforgerySetup.Filter>();

        var recommendations = app.MapGroup("/api/v1/learning-recommendations").RequireAuthorization();
        recommendations.MapGet("", ListRecommendations);
        recommendations.MapPost("/{id:guid}/complete", CompleteRecommendation)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    private static async Task<IResult> Overview(
        string? careerProfileKey,
        ProgressService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.GetOverviewAsync(careerProfileKey, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> Skills(
        string? careerProfileKey,
        ProgressService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.GetSkillsAsync(careerProfileKey, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> SetManualLevel(
        Guid skillId,
        ManualSkillLevelInput input,
        ProgressService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.SetManualLevelAsync(skillId, input, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> ListRecommendations(
        string? careerProfileKey,
        LearningRecommendationService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.ListAsync(careerProfileKey, cancellationToken),
            list => Results.Ok(list));

    private static async Task<IResult> CompleteRecommendation(
        Guid id,
        string? careerProfileKey,
        LearningRecommendationService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.CompleteAsync(id, careerProfileKey, cancellationToken),
            view => Results.Ok(view));
}
