using InterviewCoach.Api.Auth;
using InterviewCoach.Api.Errors;
using InterviewCoach.Api.Security;
using InterviewCoach.Application.Deletion;
using InterviewCoach.Infrastructure.Deletion;
using InterviewCoach.Infrastructure.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace InterviewCoach.Api.Endpoints;

public static class AccountEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/account").RequireAuthorization();

        group.MapGet("/export", Export).RequireRateLimiting("account");
        group.MapDelete("", DeleteAccount)
            .RequireRateLimiting("account")
            .AddEndpointFilter<AntiforgerySetup.Filter>()
            .AddEndpointFilter<RecentSignIn.Filter>();
    }

    private static async Task<IResult> Export(
        HttpContext context,
        AccountExportService service,
        CancellationToken cancellationToken)
    {
        var bytes = await service.ExportAsync(cancellationToken);
        context.Response.Headers.CacheControl = "no-store";
        return Results.File(bytes, "application/json", "interview-coach-export.json");
    }

    private static async Task<IResult> DeleteAccount(
        HttpContext context,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] DeleteAllInput? input,
        DeletionService service,
        CancellationToken cancellationToken)
    {
        if (input?.Confirm != "DELETE")
        {
            var error = DeletionErrors.ConfirmationRequired;
            return ProblemMapping.Problem(error.Status, error.Code, error.Detail);
        }

        var outcome = await service.DeleteAccountAsync(cancellationToken);
        if (outcome is not InterviewCoach.Application.Documents.DocumentOutcome<bool>.Ok)
        {
            return DocumentResults.ToHttp(outcome, _ => Results.NoContent());
        }

        await context.SignOutAsync(AuthSetup.CookieScheme);
        return Results.NoContent();
    }
}

