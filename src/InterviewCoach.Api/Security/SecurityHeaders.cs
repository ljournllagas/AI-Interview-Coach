namespace InterviewCoach.Api.Security;

/// <summary>
/// Response headers for every API response, including health, auth and origin-lock failures.
/// </summary>
public static class SecurityHeaders
{
    public const string ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";

    public const string StrictTransportSecurity = "max-age=31536000; includeSubDomains";

    public static void Apply(IHeaderDictionary headers, bool includeHsts)
    {
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        headers["Content-Security-Policy"] = ContentSecurityPolicy;
        if (includeHsts)
        {
            headers["Strict-Transport-Security"] = StrictTransportSecurity;
        }
    }

    public static WebApplication UseSecurityHeaders(this WebApplication app)
    {
        var includeHsts = app.Environment.IsProduction();

        app.Use(async (context, next) =>
        {
            Apply(context.Response.Headers, includeHsts);
            await next(context);
        });

        return app;
    }
}
