using InterviewCoach.Api.Security;
using InterviewCoach.Application.Documents;
using InterviewCoach.Infrastructure.Deletion;
using InterviewCoach.Infrastructure.Documents;

namespace InterviewCoach.Api.Endpoints;

public static class ResumeEndpoints
{
    private static readonly Dictionary<string, string[]> InvalidStatusErrors = new()
    {
        ["status"] = ["Use active or archived."],
    };

    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/resumes").RequireAuthorization();

        group.MapGet("", List);
        group.MapGet("/{id:guid}", Get);
        group.MapPut("/{id:guid}", Rename)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/upload-intents", CreateUploadIntent)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/complete-upload", CompleteUpload)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPut("/{id:guid}/versions/{versionId:guid}/extracted-text", UpdateExtractedText)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPut("/{id:guid}/versions/{versionId:guid}/analysis", SaveAnalysis)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/analyze", Analyze)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/archive", Archive)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/restore", Restore)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapDelete("/{id:guid}", Delete)
            .AddEndpointFilter<AntiforgerySetup.Filter>()
            .AddEndpointFilter<RecentSignIn.Filter>();
    }

    private static async Task<IResult> Delete(
        Guid id,
        DeletionService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.DeleteResumeAsync(id, cancellationToken),
            _ => Results.NoContent());

    private static async Task<IResult> List(
        string? status,
        ResumeService service,
        CancellationToken cancellationToken)
    {
        var filter = string.IsNullOrEmpty(status) ? "active" : status;
        if (filter is not ("active" or "archived"))
        {
            return TypedResults.ValidationProblem(InvalidStatusErrors);
        }

        return Results.Ok(await service.ListAsync(filter, cancellationToken));
    }

    private static async Task<IResult> Get(
        Guid id,
        ResumeService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.GetAsync(id, cancellationToken),
            detail => Results.Ok(detail));

    private static async Task<IResult> Rename(
        Guid id,
        RenameResumeInput input,
        ResumeService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.RenameAsync(id, input, cancellationToken),
            detail => Results.Ok(detail));

    private static async Task<IResult> CreateUploadIntent(
        UploadIntentInput input,
        ResumeService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.CreateUploadIntentAsync(input, cancellationToken),
            intent => Results.Ok(intent));

    private static async Task<IResult> CompleteUpload(
        CompleteUploadInput input,
        ResumeService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.CompleteUploadAsync(input, cancellationToken),
            completed => completed.Created
                ? TypedResults.Created($"/api/v1/resumes/{completed.Detail.Id}", completed.Detail)
                : Results.Ok(completed.Detail));

    private static async Task<IResult> UpdateExtractedText(
        Guid id,
        Guid versionId,
        UpdateTextInput input,
        ResumeService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.UpdateExtractedTextAsync(id, versionId, input, cancellationToken),
            detail => Results.Ok(detail));

    private static async Task<IResult> SaveAnalysis(
        Guid id,
        Guid versionId,
        System.Text.Json.JsonElement analysis,
        ResumeService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.SaveAnalysisAsync(id, versionId, analysis, cancellationToken),
            detail => Results.Ok(detail));

    private static async Task<IResult> Analyze(
        Guid id,
        AnalyzeInput input,
        ResumeService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.AnalyzeAsync(id, input.Force, cancellationToken),
            detail => Results.Ok(detail));

    private static Task<IResult> Archive(
        Guid id,
        ResumeService service,
        CancellationToken cancellationToken) =>
        SetStatus(id, "archived", service, cancellationToken);

    private static Task<IResult> Restore(
        Guid id,
        ResumeService service,
        CancellationToken cancellationToken) =>
        SetStatus(id, "active", service, cancellationToken);

    private static async Task<IResult> SetStatus(
        Guid id,
        string status,
        ResumeService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.SetStatusAsync(id, status, cancellationToken),
            detail => Results.Ok(detail));
}
