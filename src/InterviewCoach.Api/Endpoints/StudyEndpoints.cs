using InterviewCoach.Api.Security;
using InterviewCoach.Application.Study;
using InterviewCoach.Infrastructure.Study;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace InterviewCoach.Api.Endpoints;

public static class StudyEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var workspaces = app.MapGroup("/api/v1/study-workspaces").RequireAuthorization();
        workspaces.MapGet("", ListWorkspaces);
        workspaces.MapPost("", CreateWorkspace).AddEndpointFilter<AntiforgerySetup.Filter>();
        workspaces.MapGet("/{id:guid}", GetWorkspace);
        workspaces.MapPut("/{id:guid}", UpdateWorkspace).AddEndpointFilter<AntiforgerySetup.Filter>();
        workspaces.MapDelete("/{id:guid}", DeleteWorkspace).AddEndpointFilter<AntiforgerySetup.Filter>();

        workspaces.MapPost("/{id:guid}/resources", AddResource).AddEndpointFilter<AntiforgerySetup.Filter>();
        workspaces.MapPut("/{id:guid}/resources/{resourceId:guid}", UpdateResource)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        workspaces.MapDelete("/{id:guid}/resources/{resourceId:guid}", DeleteResource)
            .AddEndpointFilter<AntiforgerySetup.Filter>();

        workspaces.MapPost("/{id:guid}/lessons/generate", GenerateLesson)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        workspaces.MapPost("/{id:guid}/reference-docs/generate", GenerateReference)
            .AddEndpointFilter<AntiforgerySetup.Filter>();

        workspaces.MapPost("/{id:guid}/learning-records", AddLearningRecord)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        workspaces.MapPut("/{id:guid}/learning-records/{recordId:guid}", UpdateLearningRecord)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        workspaces.MapDelete("/{id:guid}/learning-records/{recordId:guid}", DeleteLearningRecord)
            .AddEndpointFilter<AntiforgerySetup.Filter>();

        var lessons = app.MapGroup("/api/v1/study-lessons").RequireAuthorization();
        lessons.MapGet("/{id:guid}", GetLesson);
        lessons.MapPost("/{id:guid}/complete", CompleteLesson)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        lessons.MapPost("/{id:guid}/quiz-attempts", SubmitQuizAttempt)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        lessons.MapPost("/{id:guid}/quiz-checks", CheckQuizAnswer)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        lessons.MapGet("/{id:guid}/quiz-attempts", ListQuizAttempts);
        lessons.MapPost("/{id:guid}/explain-back-attempts", SaveExplainBackAttempt)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        lessons.MapGet("/{id:guid}/explain-back-attempts", ListExplainBackAttempts);

        var attempts = app.MapGroup("/api/v1/study-quiz-attempts").RequireAuthorization();
        attempts.MapGet("/{id:guid}", GetQuizAttempt);

        var references = app.MapGroup("/api/v1/study-reference-docs").RequireAuthorization();
        references.MapGet("/{id:guid}", GetReferenceDoc);
    }

    private static async Task<IResult> ListWorkspaces(
        StudyService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.ListAsync(cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> CreateWorkspace(
        StudyWorkspaceInput? input,
        StudyService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.CreateAsync(input, cancellationToken),
            view => TypedResults.Created($"/api/v1/study-workspaces/{view.Id}", view));

    private static async Task<IResult> GetWorkspace(
        Guid id,
        StudyService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.GetAsync(id, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> UpdateWorkspace(
        Guid id,
        StudyWorkspaceUpdateInput? input,
        StudyService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.UpdateAsync(id, input, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> DeleteWorkspace(
        Guid id,
        StudyService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.DeleteAsync(id, cancellationToken),
            _ => Results.NoContent());

    private static async Task<IResult> AddResource(
        Guid id,
        StudyResourceInput? input,
        StudyService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.AddResourceAsync(id, input, cancellationToken),
            view => TypedResults.Created($"/api/v1/study-workspaces/{id}", view));

    private static async Task<IResult> UpdateResource(
        Guid id,
        Guid resourceId,
        StudyResourceInput? input,
        StudyService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.UpdateResourceAsync(id, resourceId, input, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> DeleteResource(
        Guid id,
        Guid resourceId,
        StudyService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.DeleteResourceAsync(id, resourceId, cancellationToken),
            _ => Results.NoContent());

    private static async Task<IResult> GenerateLesson(
        Guid id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] StudyLessonGenerationOptionsInput? input,
        StudyGenerationService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.GenerateLessonAsync(id, input, cancellationToken),
            view => TypedResults.Created($"/api/v1/study-lessons/{view.Id}", view));

    private static async Task<IResult> GetLesson(
        Guid id,
        StudyService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.ReadLessonAsync(id, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> CompleteLesson(
        Guid id,
        StudyService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.CompleteLessonAsync(id, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> SubmitQuizAttempt(
        Guid id,
        StudyQuizAttemptInput? input,
        StudyService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.SubmitQuizAttemptAsync(id, input, cancellationToken),
            view => TypedResults.Created($"/api/v1/study-quiz-attempts/{view.Id}", view));

    private static async Task<IResult> CheckQuizAnswer(
        Guid id,
        StudyQuizAnswerInput? input,
        StudyService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.CheckQuizAnswerAsync(id, input, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> ListQuizAttempts(
        Guid id,
        StudyService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.ListQuizAttemptsAsync(id, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> SaveExplainBackAttempt(
        Guid id,
        StudyExplainBackAttemptInput? input,
        StudyService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.SaveExplainBackAttemptAsync(id, input, cancellationToken),
            view => TypedResults.Created($"/api/v1/study-lessons/{id}/explain-back-attempts", view));

    private static async Task<IResult> ListExplainBackAttempts(
        Guid id,
        StudyService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.ListExplainBackAttemptsAsync(id, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> GetQuizAttempt(
        Guid id,
        StudyService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.ReadQuizAttemptAsync(id, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> GenerateReference(
        Guid id,
        StudyGenerationService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.GenerateReferenceAsync(id, cancellationToken),
            view => TypedResults.Created($"/api/v1/study-reference-docs/{view.Id}", view));

    private static async Task<IResult> GetReferenceDoc(
        Guid id,
        StudyService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.ReadReferenceDocAsync(id, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> AddLearningRecord(
        Guid id,
        StudyLearningRecordInput? input,
        StudyService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.AddLearningRecordAsync(id, input, cancellationToken),
            view => TypedResults.Created($"/api/v1/study-workspaces/{id}", view));

    private static async Task<IResult> UpdateLearningRecord(
        Guid id,
        Guid recordId,
        StudyLearningRecordInput? input,
        StudyService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.UpdateLearningRecordAsync(id, recordId, input, cancellationToken),
            view => Results.Ok(view));

    private static async Task<IResult> DeleteLearningRecord(
        Guid id,
        Guid recordId,
        StudyService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.DeleteLearningRecordAsync(id, recordId, cancellationToken),
            _ => Results.NoContent());
}
