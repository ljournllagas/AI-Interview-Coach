using System.Security.Claims;
using System.Threading.RateLimiting;

namespace InterviewCoach.Api.Security;

public static class RateLimitSetup
{
    public static IServiceCollection AddAppRateLimiting(
        this IServiceCollection services,
        RateLimitOptions options)
    {
        services.AddSingleton(options);
        services.AddSingleton<AuthIpRateLimiter>();
        services.AddSingleton<GeminiKeyRateLimiters>();
        services.AddScoped<GeminiKeyRateLimitFilter>();
        services.AddRateLimiter(rateLimiter =>
        {
            rateLimiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                var userId = context.User.FindFirst("user_id")?.Value;
                if (userId is null || !context.Request.Path.StartsWithSegments("/api/v1"))
                {
                    return RateLimitPartition.GetNoLimiter("none");
                }

                return RateLimitPartition.GetFixedWindowLimiter(
                    userId,
                    _ => new FixedWindowRateLimiterOptions
                    {
                        AutoReplenishment = true,
                        PermitLimit = options.Fallback.PermitLimit,
                        QueueLimit = 0,
                        Window = TimeSpan.FromSeconds(options.Fallback.WindowSeconds),
                    });
            });
            rateLimiter.AddPolicy("account", context =>
            {
                var userId = context.User.FindFirst("user_id")?.Value ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(
                    userId,
                    _ => new FixedWindowRateLimiterOptions
                    {
                        AutoReplenishment = true,
                        PermitLimit = options.Account.PermitLimit,
                        QueueLimit = 0,
                        Window = TimeSpan.FromSeconds(options.Account.WindowSeconds),
                    });
            });
            rateLimiter.OnRejected = async (context, ct) =>
            {
                TimeSpan? retry = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var value) ? value : null;
                await RateLimitProblem.WriteAsync(context.HttpContext, retry, ct);
            };
        });
        return services;
    }
}

