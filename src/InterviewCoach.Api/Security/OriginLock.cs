using System.Security.Cryptography;
using System.Text;

namespace InterviewCoach.Api.Security;

/// <summary>
/// Rejects any request that did not come through the Worker: the Cloud Run URL is public,
/// so the Worker proves itself with the shared secret in <c>X-Origin-Auth</c>.
/// </summary>
public static class OriginLock
{
    public const string HeaderName = "X-Origin-Auth";

    public static bool Allows(string? configuredSecret, string? header, bool isProduction)
    {
        if (string.IsNullOrEmpty(configuredSecret))
        {
            // Fail closed in production; local dev and tests run without a secret.
            return !isProduction;
        }

        return header is not null && CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(header),
            Encoding.UTF8.GetBytes(configuredSecret));
    }

    public static WebApplication UseOriginLock(this WebApplication app)
    {
        var secret = app.Configuration["Origin:SharedSecret"];
        var isProduction = app.Environment.IsProduction();

        app.Use(async (context, next) =>
        {
            if (!Allows(secret, context.Request.Headers[HeaderName].FirstOrDefault(), isProduction))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }

            await next(context);
        });

        return app;
    }
}
