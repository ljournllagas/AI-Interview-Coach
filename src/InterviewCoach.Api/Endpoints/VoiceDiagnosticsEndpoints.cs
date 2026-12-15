using System.Text;
using InterviewCoach.Api.Security;
using InterviewCoach.Application.Diagnostics;

namespace InterviewCoach.Api.Endpoints;

public static class VoiceDiagnosticsEndpoints
{
    public const int MaxBodyBytes = 64 * 1024;

    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/voice-diagnostics").RequireAuthorization();
        group.MapPost("/events", Ingest)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    private static async Task<IResult> Ingest(
        HttpContext context,
        VoiceDiagnosticsIngest ingest,
        CancellationToken cancellationToken)
    {
        var userKey = context.User.FindFirst("email")?.Value ?? "anonymous";

        if (context.Request.ContentLength is > MaxBodyBytes)
        {
            ingest.RecordOversized(userKey);
            return Results.NoContent();
        }

        var buffer = new byte[MaxBodyBytes + 1];
        var total = 0;
        while (total < buffer.Length)
        {
            var read = await context.Request.Body.ReadAsync(
                buffer.AsMemory(total, buffer.Length - total),
                cancellationToken);
            if (read == 0)
            {
                break;
            }

            total += read;
        }

        if (total > MaxBodyBytes)
        {
            ingest.RecordOversized(userKey);
            return Results.NoContent();
        }

        ingest.Ingest(Encoding.UTF8.GetString(buffer, 0, total), userKey);
        return Results.NoContent();
    }
}
