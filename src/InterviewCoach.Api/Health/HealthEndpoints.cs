using Microsoft.Extensions.Configuration;

namespace InterviewCoach.Api.Health;

public static class HealthEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/health/live", (IConfiguration configuration) =>
        {
            var version = configuration["App:Version"];

            return Results.Ok(new
            {
                status = "live",
                version = string.IsNullOrWhiteSpace(version) ? "dev" : version,
            });
        });
    }
}
