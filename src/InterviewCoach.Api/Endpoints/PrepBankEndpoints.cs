using InterviewCoach.Api.Errors;
using InterviewCoach.Infrastructure.PrepBank;

namespace InterviewCoach.Api.Endpoints;

public static class PrepBankEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/interview-prep").RequireAuthorization();
        group.MapGet("/{profileKey}", async (
                string profileKey,
                PrepBankQueries queries,
                CancellationToken cancellationToken) =>
            await queries.GetAsync(profileKey, cancellationToken) is { } bank
                ? Results.Ok(bank)
                : ProblemMapping.Problem(
                    StatusCodes.Status404NotFound,
                    "CAREER_PROFILE_NOT_FOUND",
                    "Career Profile not found."));
    }
}
