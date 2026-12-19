using System.Collections.Concurrent;
using System.Threading.RateLimiting;

namespace InterviewCoach.Api.Security;

public sealed class FixedWindowPartitionLimiter(int permitLimit, TimeSpan window)
{
    private readonly ConcurrentDictionary<string, FixedWindowRateLimiter> limiters = new();

    private readonly FixedWindowRateLimiterOptions options = new()
    {
        AutoReplenishment = true,
        PermitLimit = permitLimit,
        QueueLimit = 0,
        Window = window,
    };

    public ValueTask<RateLimitLease> AcquireAsync(string key, CancellationToken ct) =>
        limiters.GetOrAdd(key, _ => new FixedWindowRateLimiter(options)).AcquireAsync(1, ct);
}
