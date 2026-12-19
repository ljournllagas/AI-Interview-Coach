using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.Users;
using InterviewCoach.Infrastructure.Ai;

namespace InterviewCoach.UnitTests.Ai;

public sealed class GeminiErrorClassifierTests
{
    private static string Error(string status, string? reason = null, string? quotaId = null, string? retryDelay = null)
    {
        var details = new List<object>();
        if (reason is not null)
        {
            details.Add(new { reason });
        }

        if (quotaId is not null)
        {
            details.Add(new { reason = "RATE_LIMIT_EXCEEDED", quotaId });
        }

        if (retryDelay is not null)
        {
            details.Add(new Dictionary<string, string>
            {
                ["@type"] = "type.googleapis.com/google.rpc.RetryInfo",
                ["retryDelay"] = retryDelay,
            });
        }

        return JsonSerializer.Serialize(new { error = new { code = 429, status, details } });
    }

    [Fact]
    public void Billing_evidence_wins_over_key_evidence_and_never_wipes_a_key()
    {
        var info = GeminiErrorClassifier.Classify(
            HttpStatusCode.Forbidden,
            Error("PERMISSION_DENIED", reason: "BILLING_NOT_ENABLED"));
        Assert.Equal(GeminiErrorKind.BillingRequired, info.Kind);

        var payment = GeminiErrorClassifier.Classify(
            HttpStatusCode.PaymentRequired,
            """{"error":{"status":"FAILED_PRECONDITION","details":[{"reason":"BILLING_NOT_ENABLED"}]}}""");
        Assert.Equal(GeminiErrorKind.BillingRequired, payment.Kind);
    }

    [Fact]
    public void Explicit_key_reason_and_401_or_403_permission_denied_classify_as_key_invalid()
    {
        foreach (var reason in new[] { "API_KEY_INVALID", "API_KEY_SERVICE_BLOCKED", "API_KEY_NOT_VALID", "API_KEY_EXPIRED" })
        {
            Assert.Equal(
                GeminiErrorKind.KeyInvalid,
                GeminiErrorClassifier.Classify(HttpStatusCode.BadRequest, Error("INVALID_ARGUMENT", reason: reason)).Kind);
        }

        Assert.Equal(
            GeminiErrorKind.KeyInvalid,
            GeminiErrorClassifier.Classify(HttpStatusCode.Unauthorized, Error("UNAUTHENTICATED")).Kind);
        Assert.Equal(
            GeminiErrorKind.KeyInvalid,
            GeminiErrorClassifier.Classify(HttpStatusCode.Forbidden, Error("PERMISSION_DENIED")).Kind);
        Assert.Equal(
            GeminiErrorKind.KeyInvalid,
            GeminiErrorClassifier.Classify(
                HttpStatusCode.Forbidden,
                Error("PERMISSION_DENIED", reason: "API_KEY_INVALID")).Kind);
    }

    [Theory]
    [InlineData("generativelanguage.googleapis.com/generate_content_free_tier_requests", "free_tier", GeminiErrorKind.FreeTierQuota)]
    [InlineData("generate_content.PaidTierRequests", "paid_tier", GeminiErrorKind.RateLimited)]
    public void Structured_429_quota_evidence_maps_free_and_rate_limited(string quota, string tierMarker, GeminiErrorKind expected)
    {
        var info = GeminiErrorClassifier.Classify(
            HttpStatusCode.TooManyRequests,
            Error("RESOURCE_EXHAUSTED", quotaId: quota + ", PerMinute", retryDelay: "42s"));
        Assert.Equal(expected, info.Kind);
        Assert.Equal(42, info.RetryAfterSeconds);
        if (tierMarker == "free_tier") Assert.Equal(KeyTiers.Free, info.Tier);
        if (tierMarker == "paid_tier") Assert.Equal(KeyTiers.Paid, info.Tier);
    }

    [Fact]
    public void Structured_429_without_free_marker_or_rate_limit_marker_is_quota_exceeded()
    {
        var info = GeminiErrorClassifier.Classify(
            HttpStatusCode.TooManyRequests,
            Error("RESOURCE_EXHAUSTED", quotaId: "generate_content_requests_per_day"));
        Assert.Equal(GeminiErrorKind.QuotaExceeded, info.Kind);
        Assert.Equal(60, info.RetryAfterSeconds);
    }

    [Fact]
    public void Bare_429_is_transient_and_retry_after_header_is_clamped()
    {
        var bare = GeminiErrorClassifier.Classify(HttpStatusCode.TooManyRequests, "{}");
        Assert.Equal(GeminiErrorKind.Transient, bare.Kind);

        var fromHeader = GeminiErrorClassifier.Classify(
            HttpStatusCode.TooManyRequests,
            Error("RESOURCE_EXHAUSTED", quotaId: "free_tier"),
            retryAfterHeader: "9999");
        Assert.Equal(3600, fromHeader.RetryAfterSeconds);
    }

    [Fact]
    public void Other_4xx_are_provider_error_and_5xx_are_transient()
    {
        Assert.Equal(GeminiErrorKind.ProviderError, GeminiErrorClassifier.Classify(HttpStatusCode.BadRequest, Error("INVALID_ARGUMENT")).Kind);
        Assert.Equal(GeminiErrorKind.Transient, GeminiErrorClassifier.Classify(HttpStatusCode.InternalServerError, "{}").Kind);
        Assert.Equal(GeminiErrorKind.Transient, GeminiErrorClassifier.Classify(HttpStatusCode.ServiceUnavailable, null).Kind);
        Assert.Equal(GeminiErrorKind.ProviderError, GeminiErrorClassifier.Classify(HttpStatusCode.BadRequest, "not json").Kind);
    }
}
