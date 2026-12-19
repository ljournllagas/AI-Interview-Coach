using System.Security.Claims;
using System.Threading.RateLimiting;

namespace InterviewCoach.Api.Security;

public sealed class GeminiKeyRateLimitFilter(GeminiKeyRateLimiters limiters) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var userId = http.User.FindFirst("user_id")?.Value ?? "unknown";
        var ip = RateLimitProblem.ClientIp(http, "unknown");
        using var userLease = await limiters.UserLimiter.AcquireAsync(userId, http.RequestAborted);
        using var ipLease = await limiters.IpLimiter.AcquireAsync(ip, http.RequestAborted);
        if (!userLease.IsAcquired || !ipLease.IsAcquired)
        {
            var retry = RetryAfter(userLease) ?? RetryAfter(ipLease);
            await RateLimitProblem.WriteAsync(http, retry, http.RequestAborted);
            return new HandledResult();
        }

        return await next(context);
    }

    private static TimeSpan? RetryAfter(RateLimitLease lease) =>
        lease.TryGetMetadata(MetadataName.RetryAfter, out var value) ? value : null;

    private sealed class HandledResult : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext) => Task.CompletedTask;
    }
}
