using InterviewCoach.Api.Security;
using InterviewCoach.Application.DeveloperProfiles;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.DeveloperProfiles;

namespace InterviewCoach.Api.Endpoints;

public static class DeveloperProfileEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/developer-profile").RequireAuthorization();

        group.MapGet("", async (DeveloperProfileService profiles, CancellationToken cancellationToken) =>
            Results.Ok(await profiles.GetAsync(cancellationToken)));

        group.MapPut("", Update)
            .AddEndpointFilter<AntiforgerySetup.Filter>();
    }

    private static async Task<IResult> Update(
        DeveloperProfileInput input,
        DeveloperProfileService profiles,
        CareerProfileQueries careerProfiles,
        CancellationToken cancellationToken)
    {
        var errors = input.Validate();
        if (!errors.ContainsKey("defaultCareerProfileKey") && input.DefaultCareerProfileKey is { } key)
        {
            var stored = await profiles.GetAsync(cancellationToken);
            if (key != stored.DefaultCareerProfileKey
                && !await careerProfiles.IsActiveAsync(key, cancellationToken))
            {
                errors["defaultCareerProfileKey"] = ["Choose a published Career Profile."];
            }
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        return Results.Ok(await profiles.UpdateAsync(input, cancellationToken));
    }
}
