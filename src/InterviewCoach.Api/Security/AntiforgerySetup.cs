using Microsoft.AspNetCore.Antiforgery;

namespace InterviewCoach.Api.Security;

public static class AntiforgerySetup
{
    public const string HeaderName = "X-CSRF-TOKEN";

    public static IServiceCollection AddAppAntiforgery(this IServiceCollection services) =>
        services.AddAntiforgery(options => options.HeaderName = HeaderName);

    // Runs after authorization (endpoint filters execute once the endpoint is selected), so an
    // expired session gets 401 before a missing token gets 400 (R17).
    public sealed class Filter(IAntiforgery antiforgery) : IEndpointFilter
    {
        public async ValueTask<object?> InvokeAsync(
            EndpointFilterInvocationContext context,
            EndpointFilterDelegate next)
        {
            try
            {
                await antiforgery.ValidateRequestAsync(context.HttpContext);
            }
            catch (AntiforgeryValidationException)
            {
                return TypedResults.Problem(
                    title: "Invalid antiforgery token",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            return await next(context);
        }
    }
}
