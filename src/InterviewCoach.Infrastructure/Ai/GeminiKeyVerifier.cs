using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Settings;
using InterviewCoach.Infrastructure.Ai;

namespace InterviewCoach.Infrastructure.Ai;

public sealed class GeminiKeyVerifier(HttpClient http, GeminiOptions options) : IGeminiKeyVerifier
{
    private const string BaseUrl = "https://generativelanguage.googleapis.com";

    public async Task<GeminiKeyVerification> VerifyAsync(string apiKey, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(
            HttpMethod.Get,
            $"{BaseUrl}/{options.ApiVersion}/models/{Uri.EscapeDataString(options.EconomyModelId)}");
        message.Headers.Add("x-goog-api-key", apiKey);

        try
        {
            using var response = await http.SendAsync(message, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            if (response.IsSuccessStatusCode)
            {
                return IsModelObject(body)
                    ? new GeminiKeyVerification(GeminiKeyVerificationKind.Valid)
                    : new GeminiKeyVerification(GeminiKeyVerificationKind.Failed);
            }

            var retryAfter = response.Headers.RetryAfter?.Delta?.TotalSeconds.ToString(
                System.Globalization.CultureInfo.InvariantCulture);
            var info = GeminiErrorClassifier.Classify(response.StatusCode, body, retryAfter);
            return info.Kind switch
            {
                GeminiErrorKind.BillingRequired => new GeminiKeyVerification(GeminiKeyVerificationKind.BillingRequired),
                GeminiErrorKind.KeyInvalid => new GeminiKeyVerification(GeminiKeyVerificationKind.InvalidKey),
                GeminiErrorKind.FreeTierQuota or GeminiErrorKind.RateLimited or GeminiErrorKind.QuotaExceeded =>
                    new GeminiKeyVerification(GeminiKeyVerificationKind.QuotaLimited, info.Tier),
                _ when response.StatusCode == HttpStatusCode.TooManyRequests =>
                    new GeminiKeyVerification(GeminiKeyVerificationKind.QuotaLimited, info.Tier),
                _ when (int)response.StatusCode >= 500 =>
                    new GeminiKeyVerification(GeminiKeyVerificationKind.Unavailable),
                _ => new GeminiKeyVerification(GeminiKeyVerificationKind.Failed),
            };
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new GeminiKeyVerification(GeminiKeyVerificationKind.Unavailable);
        }
        catch (HttpRequestException)
        {
            return new GeminiKeyVerification(GeminiKeyVerificationKind.Unavailable);
        }
    }

    private static bool IsModelObject(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("name", out var name)
                && name.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(name.GetString());
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
