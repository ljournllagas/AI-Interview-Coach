using Microsoft.AspNetCore.Diagnostics;

namespace InterviewCoach.Api.Errors;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        logger.LogError("Unhandled API exception of type {ExceptionType}.", exception.GetType().Name);
        if (httpContext.Response.HasStarted)
        {
            return false;
        }

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        httpContext.Response.ContentType = "application/problem+json";
        await httpContext.Response.WriteAsJsonAsync(
            new
            {
                title = "INTERNAL_ERROR",
                status = 500,
                detail = "Something went wrong. Try again.",
                code = "INTERNAL_ERROR",
            },
            cancellationToken);
        return true;
    }
}
