using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Domain.Users;

namespace InterviewCoach.Infrastructure.Ai;

public sealed class GeminiLiveTokenIssuer(
    HttpClient http,
    GeminiOptions options,
    IGeminiCredentialProvider credentials,
    TimeProvider clock) : ILiveTokenIssuer
{
    private const string BaseUrl = "https://generativelanguage.googleapis.com";

    public async Task<LiveToken> IssueAsync(LiveTokenRequest request, CancellationToken ct)
    {
        var credential = await credentials.ResolveAsync(ct);
        var now = clock.GetUtcNow();
        var expiresAt = now.AddMinutes(30);
        var newSessionExpiresAt = now.AddMinutes(5);
        var model = request.ModelId.StartsWith("models/", StringComparison.Ordinal)
            ? request.ModelId
            : $"models/{request.ModelId}";

        var body = new
        {
            uses = 1,
            expireTime = Format(expiresAt),
            newSessionExpireTime = Format(newSessionExpiresAt),
            bidiGenerateContentSetup = new
            {
                model,
                systemInstruction = new
                {
                    parts = new[] { new { text = request.SystemInstruction } },
                },
                generationConfig = new { responseModalities = new[] { "AUDIO" } },
                inputAudioTranscription = new { },
                outputAudioTranscription = new { },
                realtimeInputConfig = new
                {
                    automaticActivityDetection = new
                    {
                        disabled = false,
                        startOfSpeechSensitivity = "START_SENSITIVITY_HIGH",
                        endOfSpeechSensitivity = "END_SENSITIVITY_LOW",
                        prefixPaddingMs = 300,
                        silenceDurationMs = 1800,
                    },
                },
                contextWindowCompression = new { slidingWindow = new { } },
                sessionResumption = new { },
            },
        };

        try
        {
            using var message = new HttpRequestMessage(
                HttpMethod.Post,
                $"{BaseUrl}/{options.ApiVersion}/auth_tokens")
            {
                Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
            };
            message.Headers.Add("x-goog-api-key", credential.ApiKey);

            using var response = await http.SendAsync(message, ct);
            var text = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
            {
                var retryAfter = response.Headers.RetryAfter?.Delta?.TotalSeconds.ToString(
                    System.Globalization.CultureInfo.InvariantCulture);
                var info = GeminiErrorClassifier.Classify(response.StatusCode, text, retryAfter);
                switch (info.Kind)
                {
                    case GeminiErrorKind.BillingRequired:
                        throw new AiBillingRequiredException();
                    case GeminiErrorKind.KeyInvalid:
                        await credentials.MarkInvalidAsync(credential, ct);
                        throw new AiKeyInvalidException();
                    case GeminiErrorKind.FreeTierQuota:
                        await credentials.RecordTierAsync(credential, KeyTiers.Free, ct);
                        throw new AiFreeTierQuotaException(info.RetryAfterSeconds ?? 60);
                    case GeminiErrorKind.RateLimited:
                        if (info.Tier is not null)
                        {
                            await credentials.RecordTierAsync(credential, info.Tier, ct);
                        }

                        throw new AiRateLimitException(info.RetryAfterSeconds ?? 60);
                    case GeminiErrorKind.QuotaExceeded:
                        if (info.Tier is not null)
                        {
                            await credentials.RecordTierAsync(credential, info.Tier, ct);
                        }

                        throw new AiQuotaExceededException(info.RetryAfterSeconds ?? 60);
                    case GeminiErrorKind.ProviderError:
                        throw new AiProviderException();
                    default:
                        throw new AiProviderUnavailableException();
                }
            }

            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            var token = root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("name", out var name)
                && name.ValueKind == JsonValueKind.String
                ? name.GetString()
                : null;
            if (string.IsNullOrWhiteSpace(token))
            {
                throw new AiProviderUnavailableException();
            }

            return new LiveToken(token, request.ModelId, expiresAt, newSessionExpiresAt);
        }
        catch (AiException)
        {
            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            throw new AiProviderUnavailableException();
        }
    }

    private static string Format(DateTimeOffset value) =>
        value.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture);
}
