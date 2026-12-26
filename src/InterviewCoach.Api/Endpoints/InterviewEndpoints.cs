using InterviewCoach.Api.Security;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Infrastructure.Deletion;
using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.Api.Endpoints;

public static class InterviewEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/interviews").RequireAuthorization();

        group.MapGet("", List);
        group.MapPost("", Create)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapGet("/{id:guid}", Get);
        group.MapPost("/{id:guid}/start", Start)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/pause", Pause)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/resume", Resume)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/complete", Complete)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/abandon", Abandon)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/heartbeat", Heartbeat)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/live-token", LiveToken)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/transcript-segments", TranscriptSegments)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/continue-in-text", ContinueInText)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/answers", Answer)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/turns/{turnId:guid}/evaluate", Evaluate)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/turns/{turnId:guid}/score-checks", CreateScoreCheck)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/turns/{turnId:guid}/hints", Hint)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapPost("/{id:guid}/report/retry", RetryReport)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
        group.MapGet("/{id:guid}/report", GetReport);
        group.MapGet("/{id:guid}/transcript", Transcript);
        group.MapDelete("/{id:guid}", Delete)
            .AddEndpointFilter<AntiforgerySetup.Filter>()
            .AddEndpointFilter<RecentSignIn.Filter>();
    }

    private static async Task<IResult> Delete(
        Guid id,
        DeletionService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.DeleteInterviewAsync(id, cancellationToken),
            _ => Results.NoContent());

    private static async Task<IResult> List(
        string? status,
        string? careerProfileKey,
        InterviewService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.ListAsync(status, careerProfileKey, cancellationToken),
            items => Results.Ok(items));

    private static async Task<IResult> Create(
        CreateInterviewInput input,
        InterviewService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.CreateAsync(input, cancellationToken),
            envelope => TypedResults.Created($"/api/v1/interviews/{envelope.Interview.Id}", envelope));

    private static async Task<IResult> Get(
        Guid id,
        InterviewService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.GetAsync(id, cancellationToken),
            detail => Results.Ok(detail));

    private static async Task<IResult> Start(
        Guid id,
        InterviewService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.StartAsync(id, cancellationToken),
            envelope => Results.Ok(envelope));

    private static async Task<IResult> LiveToken(
        Guid id,
        HttpContext context,
        LiveTokenService service,
        CancellationToken cancellationToken)
    {
        var connectionId = context.Request.Headers["X-Voice-Connection-Id"].FirstOrDefault()?.Trim();
        if (connectionId is { Length: > 100 })
        {
            connectionId = connectionId[..100];
        }

        var attemptText = context.Request.Headers["X-Voice-Attempt"].FirstOrDefault();
        var attempt = int.TryParse(attemptText, out var parsed) && parsed > 0 ? parsed : (int?)null;
        return DocumentResults.ToHttp(
            await service.IssueAsync(id, connectionId, attempt, cancellationToken),
            view => Results.Ok(view));
    }

    private static async Task<IResult> TranscriptSegments(
        Guid id,
        TranscriptSegmentBatch batch,
        TranscriptSegmentService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.AppendAsync(id, batch, cancellationToken),
            response => Results.Ok(response));

    private static async Task<IResult> ContinueInText(
        Guid id,
        InterviewService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.ContinueInTextAsync(id, cancellationToken),
            envelope => Results.Ok(envelope));

    private static async Task<IResult> Answer(
        Guid id,
        AnswerInput input,
        InterviewTurnService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.AnswerAsync(id, input, cancellationToken),
            envelope => Results.Ok(envelope));

    private static async Task<IResult> Transcript(
        Guid id,
        InterviewTurnService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.TranscriptAsync(id, cancellationToken),
            transcript => Results.Ok(transcript));

    private static async Task<IResult> Evaluate(
        Guid id,
        Guid turnId,
        AnswerEvaluationService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.EvaluateAsync(id, turnId, cancellationToken),
            evaluation => Results.Ok(evaluation));

    private static async Task<IResult> CreateScoreCheck(
        Guid id,
        Guid turnId,
        ScoreCheckInput? input,
        ScoreCheckService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.CreateAsync(id, turnId, input, cancellationToken),
            check => Results.Ok(check));

    private static async Task<IResult> Hint(
        Guid id,
        Guid turnId,
        HintInput? input,
        LearningHintService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.HintAsync(id, turnId, input, cancellationToken),
            envelope => Results.Ok(envelope));

    private static async Task<IResult> GetReport(
        Guid id,
        ReportService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.ReadAsync(id, cancellationToken),
            report => Results.Ok(report));

    private static async Task<IResult> RetryReport(
        Guid id,
        ReportService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.RetryAsync(id, cancellationToken),
            report => Results.Ok(report));

    private static async Task<IResult> Pause(
        Guid id,
        InterviewService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.PauseAsync(id, cancellationToken),
            envelope => Results.Ok(envelope));

    private static async Task<IResult> Resume(
        Guid id,
        InterviewService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.ResumeAsync(id, cancellationToken),
            envelope => Results.Ok(envelope));

    private static async Task<IResult> Complete(
        Guid id,
        InterviewService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.CompleteAsync(id, cancellationToken),
            envelope => Results.Ok(envelope));

    private static async Task<IResult> Abandon(
        Guid id,
        InterviewService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.AbandonAsync(id, cancellationToken),
            envelope => Results.Ok(envelope));

    private static async Task<IResult> Heartbeat(
        Guid id,
        InterviewService service,
        CancellationToken cancellationToken) =>
        DocumentResults.ToHttp(
            await service.HeartbeatAsync(id, cancellationToken),
            result => result.Ended ? Results.Ok(result.Envelope) : Results.NoContent());
}
