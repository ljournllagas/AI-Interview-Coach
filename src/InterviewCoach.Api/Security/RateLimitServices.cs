using System.Globalization;
using System.Threading.RateLimiting;

namespace InterviewCoach.Api.Security;

public sealed class AuthIpRateLimiter(RateLimitOptions options)
{
    private readonly FixedWindowPartitionLimiter limiter = new(
        options.Auth.PermitLimit,
        TimeSpan.FromSeconds(options.Auth.WindowSeconds));

    public ValueTask<RateLimitLease> AcquireAsync(string ip, CancellationToken ct) =>
        limiter.AcquireAsync(ip, ct);
}

public sealed class GeminiKeyRateLimiters(RateLimitOptions options)
{
    public FixedWindowPartitionLimiter UserLimiter { get; } = new(
        options.GeminiKey.PermitLimit,
        TimeSpan.FromSeconds(options.GeminiKey.WindowSeconds));

    public FixedWindowPartitionLimiter IpLimiter { get; } = new(
        options.GeminiKey.IpPermitLimit,
        TimeSpan.FromSeconds(options.GeminiKey.WindowSeconds));
}

public static class RateLimitProblem
{
    public static string ClientIp(HttpContext context, string fallback)
    {
        var header = context.Request.Headers["CF-Connecting-IP"].ToString();
        if (!string.IsNullOrWhiteSpace(header))
        {
            return header.Trim();
        }

        return context.Connection.RemoteIpAddress?.ToString() ?? fallback;
    }

    public static async Task WriteAsync(HttpContext context, TimeSpan? retryAfter, CancellationToken ct)
    {
        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.Response.ContentType = "application/problem+json";
        if (retryAfter is { } delay)
        {
            context.Response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(delay.TotalSeconds))
                .ToString(CultureInfo.InvariantCulture);
        }
        else
        {
            context.Response.Headers.RetryAfter = "60";
        }

        await context.Response.WriteAsJsonAsync(
            new
            {
                title = "RATE_LIMITED",
                status = 429,
                detail = "Too many requests. Wait a moment and try again.",
                code = "RATE_LIMITED",
            },
            ct);
    }
}
