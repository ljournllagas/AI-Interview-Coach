using InterviewCoach.Api.Security;
using InterviewCoach.Application.Content;
using InterviewCoach.Infrastructure.Content;

namespace InterviewCoach.Api.Endpoints;

public static class ContentReportEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/content-reports").RequireAuthorization();
        group.MapPut("", async (
                ContentReportInput? input,
                ContentReportService service,
                CancellationToken cancellationToken) =>
            DocumentResults.ToHttp(await service.SaveAsync(input, cancellationToken), _ => Results.NoContent()))
            .AddEndpointFilter<AntiforgerySetup.Filter>();
    }
}
