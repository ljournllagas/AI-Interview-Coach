using System.Globalization;
using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.Users;

namespace InterviewCoach.Infrastructure.Ai;

public static class GeminiErrorClassifier
{
    private static readonly HashSet<string> ExplicitKeyReasons = new(StringComparer.OrdinalIgnoreCase)
    {
        "API_KEY_INVALID",
        "API_KEY_SERVICE_BLOCKED",
        "API_KEY_NOT_VALID",
        "API_KEY_EXPIRED",
    };

    private static readonly HashSet<string> BillingReasons = new(StringComparer.OrdinalIgnoreCase)
    {
        "BILLING_NOT_ENABLED",
        "CONSUMER_SUSPENDED",
        "BillingDisabled",
    };

    public static GeminiErrorInfo Classify(
        HttpStatusCode status,
        string? body,
        string? retryAfterHeader = null)
    {
        var parsed = Parse(body);
        var code = (int)status;
        var retryAfter = parsed.RetryAfterSeconds ?? ParseHeader(retryAfterHeader) ?? 60;

        if (code == 402
            || parsed.Reasons.Any(BillingReasons.Contains)
            || (parsed.Status is not null && BillingReasons.Contains(parsed.Status)))
        {
            return new GeminiErrorInfo(GeminiErrorKind.BillingRequired, parsed.Tier, null);
        }

        if (parsed.Reasons.Any(ExplicitKeyReasons.Contains))
        {
            return new GeminiErrorInfo(GeminiErrorKind.KeyInvalid, null, null);
        }

        if ((code == 401 && string.Equals(parsed.Status, "UNAUTHENTICATED", StringComparison.OrdinalIgnoreCase))
            || (code == 403 && string.Equals(parsed.Status, "PERMISSION_DENIED", StringComparison.OrdinalIgnoreCase)))
        {
            return new GeminiErrorInfo(GeminiErrorKind.KeyInvalid, null, null);
        }

        if (code == 429)
        {
            if (parsed.HasError && parsed.HasQuotaInfo)
            {
                if (string.Equals(parsed.Tier, KeyTiers.Free, StringComparison.Ordinal))
                {
                    return new GeminiErrorInfo(GeminiErrorKind.FreeTierQuota, KeyTiers.Free, retryAfter);
                }

                if (parsed.IsRateLimited)
                {
                    return new GeminiErrorInfo(GeminiErrorKind.RateLimited, parsed.Tier, retryAfter);
                }

                return new GeminiErrorInfo(GeminiErrorKind.QuotaExceeded, parsed.Tier, retryAfter);
            }

            return new GeminiErrorInfo(GeminiErrorKind.Transient, parsed.Tier, retryAfter);
        }

        if (code >= 500)
        {
            return new GeminiErrorInfo(GeminiErrorKind.Transient, parsed.Tier, retryAfter);
        }

        return new GeminiErrorInfo(GeminiErrorKind.ProviderError, null, null);
    }

    private static int? ParseHeader(string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)
            && int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds)
            && seconds > 0)
        {
            return Math.Clamp(seconds, 1, 3600);
        }

        return null;
    }

    private static ParsedError Parse(string? body)
    {
        var result = new ParsedError();
        if (string.IsNullOrWhiteSpace(body))
        {
            return result;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("error", out var error)
                || error.ValueKind != JsonValueKind.Object)
            {
                return result;
            }

            result.HasError = true;
            if (error.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.String)
            {
                result.Status = status.GetString();
            }

            if (error.TryGetProperty("details", out var details) && details.ValueKind == JsonValueKind.Array)
            {
                foreach (var detail in details.EnumerateArray())
                {
                    if (detail.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    if (detail.TryGetProperty("reason", out var reason) && reason.ValueKind == JsonValueKind.String)
                    {
                        result.Reasons.Add(reason.GetString()!);
                    }

                    if (detail.TryGetProperty("retryDelay", out var delay) && delay.ValueKind == JsonValueKind.String)
                    {
                        result.RetryAfterSeconds ??= ParseDelay(delay.GetString());
                    }

                    if (detail.TryGetProperty("violations", out var violations)
                        && violations.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var violation in violations.EnumerateArray())
                        {
                            ReadQuota(violation, result);
                        }
                    }

                    AddQuotaText(detail, "quotaMetric", result);
                    AddQuotaText(detail, "quotaId", result);
                }
            }
        }
        catch (JsonException)
        {
            return new ParsedError();
        }

        return result;
    }

    private static void ReadQuota(JsonElement violation, ParsedError result)
    {
        if (violation.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        AddQuotaText(violation, "quotaMetric", result);
        AddQuotaText(violation, "quotaId", result);
    }

    private static void AddQuotaText(JsonElement element, string property, ParsedError result)
    {
        if (!element.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.String)
        {
            return;
        }

        var text = value.GetString()!;
        result.HasQuotaInfo = true;
        if (text.Contains("free_tier", StringComparison.OrdinalIgnoreCase)
            || text.Contains("freetier", StringComparison.OrdinalIgnoreCase))
        {
            result.Tier = KeyTiers.Free;
        }
        else if (text.Contains("paid_tier", StringComparison.OrdinalIgnoreCase)
                 || text.Contains("paidtier", StringComparison.OrdinalIgnoreCase))
        {
            result.Tier = KeyTiers.Paid;
        }

        if (text.Contains("PerMinute", StringComparison.OrdinalIgnoreCase)
            || text.Contains("per_minute", StringComparison.OrdinalIgnoreCase)
            || text.Contains("RateLimit", StringComparison.OrdinalIgnoreCase))
        {
            result.IsRateLimited = true;
            result.HasQuotaInfo = true;
        }
    }

    private static int? ParseDelay(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var text = value.Trim();
        if (text.EndsWith("s", StringComparison.OrdinalIgnoreCase))
        {
            text = text[..^1];
        }

        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
            && seconds > 0
            ? Math.Clamp((int)Math.Ceiling(seconds), 1, 3600)
            : null;
    }

    private sealed class ParsedError
    {
        public bool HasError { get; set; }

        public string? Status { get; set; }

        public List<string> Reasons { get; } = [];

        public bool HasQuotaInfo { get; set; }

        public bool IsRateLimited { get; set; }

        public string? Tier { get; set; }

        public int? RetryAfterSeconds { get; set; }
    }
}
