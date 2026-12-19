using System.Threading.RateLimiting;

namespace InterviewCoach.Api.Security;

public sealed class AuthIpRateLimitMiddleware(RequestDelegate next, AuthIpRateLimiter limiter)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        if (HttpMethods.IsGet(context.Request.Method)
            && path is "/auth/login" or "/auth/signin-google")
        {
            var ip = RateLimitProblem.ClientIp(context, "unknown");
            using var lease = await limiter.AcquireAsync(ip, context.RequestAborted);
            if (!lease.IsAcquired)
            {
                await RateLimitProblem.WriteAsync(context, RetryAfter(lease), context.RequestAborted);
                return;
            }
        }

        await next(context);
    }

    private static TimeSpan? RetryAfter(RateLimitLease lease) =>
        lease.TryGetMetadata(MetadataName.RetryAfter, out var value) ? value : null;
}
