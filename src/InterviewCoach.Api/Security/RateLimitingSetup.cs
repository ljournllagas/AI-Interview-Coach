using System.Threading.RateLimiting;
using InterviewCoach.Api.Networking;
using Microsoft.AspNetCore.RateLimiting;

namespace InterviewCoach.Api.Security;

public static class RateLimitingSetup
{
    public const string SignInPolicy = "sign-in";
    public const string GeminiPolicy = "gemini";

    private const string SignInPath = "/auth/login";
    private const string CallbackPath = "/auth/signin-google";

    public static IServiceCollection AddAppRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                var policy = Policy(context);
                if (policy is null)
                {
                    return RateLimitPartition.GetNoLimiter("unlimited");
                }

                var permitLimit = policy == SignInPolicy
                    ? configuration.GetValue("RateLimiting:SignInPerMinute", 10)
                    : configuration.GetValue("RateLimiting:GeminiPerMinute", 20);

                if (permitLimit <= 0)
                {
                    return RateLimitPartition.GetNoLimiter(policy);
                }

                var logger = context.RequestServices.GetRequiredService<ILoggerFactory>()
                    .CreateLogger(typeof(RateLimitingSetup));
                var clientIp = ClientIpResolver.Resolve(
                    context,
                    configuration.GetValue("ForwardedHeaders:TrustCfConnectingIp", false),
                    logger);

                return RateLimitPartition.GetFixedWindowLimiter($"{policy}:{clientIp}", _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                });
            });
        });

        return services;
    }

    private static string? Policy(HttpContext context)
    {
        var path = context.Request.Path;
        if (path == SignInPath || path == CallbackPath)
        {
            return SignInPolicy;
        }

        return context.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;
    }
}
