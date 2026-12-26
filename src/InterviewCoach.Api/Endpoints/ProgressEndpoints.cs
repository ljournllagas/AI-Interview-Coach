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
        progress.MapGet("/activity", Activity);
        progress.MapGet("/readiness", Readiness);
        progress.MapPut("/skills/{skillId:guid}/manual-level", SetManualLevel)
            .AddEndpointFilter<AntiforgerySetup.Filter>();

        var recommendations = app.MapGroup("/api/v1/learning-recommendations").RequireAuthorization();
        recommendations.MapGet("", ListRecommendations);
        recommendations.MapPost("/{id:guid}/complete", CompleteRecommendation)
            .AddEndpointFilter<AntiforgerySetup.Filter>();

        var plan = app.MapGroup("/api/v1/learning-plan").RequireAuthorization();
        plan.MapGet("", GetLearningPlan);
        plan.MapPost("/sync", SyncLearningPlan)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        plan.MapPost("/items", AddLearningPlanItem)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        plan.MapPost("/items/{id:guid}/complete", CompleteLearningPlanItem)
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

    private static async Task<IResult> Activity(
        HttpContext context,
        ProgressActivityService service,
        CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(await service.ReadAsync(cancellationToken));
    }

    // Read on each request, so the setting turns the route off without a redeploy of the web app.
    private static async Task<IResult> Readiness(
        string? careerProfileKey,
        string? targetLevel,
        IConfiguration configuration,
        ReadinessService service,
        CancellationToken cancellationToken) =>
        configuration.GetValue<bool>("Features:InterviewReadiness")
            ? DocumentResults.ToHttp(
                await service.GetAsync(careerProfileKey, targetLevel, cancellationToken),
                view => Results.Ok(view))
            : Results.NotFound();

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

    private static async Task<IResult> GetLearningPlan(
        string? careerProfileKey,
        LearningPlanService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.GetAsync(careerProfileKey, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> SyncLearningPlan(
        string? careerProfileKey,
        LearningPlanService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.SyncAsync(careerProfileKey, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> AddLearningPlanItem(
        string? careerProfileKey,
        string? competencyKey,
        LearningPlanService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.AddItemAsync(careerProfileKey, competencyKey, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> CompleteLearningPlanItem(
        Guid id,
        string? careerProfileKey,
        LearningPlanService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.CompleteAsync(id, careerProfileKey, cancellationToken),
            view => Results.Ok(view));
}
