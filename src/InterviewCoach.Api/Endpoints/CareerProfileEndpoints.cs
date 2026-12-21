using InterviewCoach.Api.Errors;
using InterviewCoach.Infrastructure.CareerProfiles;

namespace InterviewCoach.Api.Endpoints;

public static class CareerProfileEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/career-profiles").RequireAuthorization();

        group.MapGet("", async (CareerProfileQueries queries, CancellationToken cancellationToken) =>
            Results.Ok(await queries.ListAsync(cancellationToken)));

        group.MapGet("/{key}", async (
                string key,
                CareerProfileQueries queries,
                CancellationToken cancellationToken) =>
            await queries.GetAsync(key, cancellationToken) is { } profile
                ? Results.Ok(profile)
                : NotFound());

        group.MapGet("/{key}/competencies", async (
                string key,
                int? version,
                CareerProfileQueries queries,
                CancellationToken cancellationToken) =>
            await queries.GetCompetenciesAsync(key, version, cancellationToken) is { } competencies
                ? Results.Ok(competencies)
                : NotFound());

        group.MapGet("/{key}/rubric", async (
                string key,
                int? version,
                CareerProfileQueries queries,
                CancellationToken cancellationToken) =>
            await queries.GetRubricAsync(key, version, cancellationToken) is { } rubric
                ? Results.Ok(rubric)
                : NotFound());

        group.MapGet("/{key}/competencies/{competencyKey}/hub", async (
                string key,
                string competencyKey,
                CompetencyHubService service,
                CancellationToken cancellationToken) =>
            DocumentResults.ToHttp(
                await service.GetAsync(key, competencyKey, cancellationToken),
                Results.Ok));
    }

    private static IResult NotFound() =>
        ProblemMapping.Problem(
            StatusCodes.Status404NotFound,
            "CAREER_PROFILE_NOT_FOUND",
            "Career Profile not found.");
}
