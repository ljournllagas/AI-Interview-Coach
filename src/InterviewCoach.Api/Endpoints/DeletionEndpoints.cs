using InterviewCoach.Api.Errors;
using InterviewCoach.Api.Security;
using InterviewCoach.Application.Deletion;
using InterviewCoach.Infrastructure.Deletion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace InterviewCoach.Api.Endpoints;

public static class DeletionEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/data").RequireAuthorization();

        group.MapDelete("", DeleteAll)
            .AddEndpointFilter<AntiforgerySetup.Filter>()
            .AddEndpointFilter<RecentSignIn.Filter>();
    }

    private static async Task<IResult> DeleteAll(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] DeleteAllInput? input,
        DeletionService service,
        CancellationToken cancellationToken)
    {
        if (input?.Confirm != "DELETE")
        {
            var error = DeletionErrors.ConfirmationRequired;
            return ProblemMapping.Problem(error.Status, error.Code, error.Detail);
        }

        return DocumentResults.ToHttp(await service.DeleteAllAsync(cancellationToken), _ => Results.NoContent());
    }
}
