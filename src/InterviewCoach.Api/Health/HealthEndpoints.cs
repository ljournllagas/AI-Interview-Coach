using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Api.Health;

public static class HealthEndpoints
{
    private static readonly TimeSpan ReadinessTimeout = TimeSpan.FromSeconds(3);

    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/health/live", (IConfiguration configuration) =>
            Results.Ok(new
            {
                status = "live",
                version = Version(configuration),
            }));

        app.MapGet("/health/ready", async (
            AppDbContext db,
            IConfiguration configuration,
            CancellationToken cancellationToken) =>
        {
            var databaseReady = await CanConnectAsync(db, cancellationToken);
            var missingConfig = RequiredConfig.Missing(configuration);
            var configReady = missingConfig.Count == 0;
            var ready = databaseReady && configReady;
            var body = new
            {
                status = ready ? "ready" : "not_ready",
                version = Version(configuration),
                checks = new
                {
                    database = databaseReady ? "ok" : "unreachable",
                    config = configReady ? (object)"ok" : missingConfig,
                },
            };

            return ready
                ? Results.Ok(body)
                : Results.Json(body, statusCode: StatusCodes.Status503ServiceUnavailable);
        });
    }

    private static string Version(IConfiguration configuration)
    {
        var version = configuration["App:Version"];

        return string.IsNullOrWhiteSpace(version) ? "dev" : version;
    }

    private static async Task<bool> CanConnectAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ReadinessTimeout);

        try
        {
            return await db.Database.CanConnectAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
