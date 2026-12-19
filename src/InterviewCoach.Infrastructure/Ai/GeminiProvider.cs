using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Settings;
using InterviewCoach.Domain.Settings;
using InterviewCoach.Domain.Users;
using Json.Schema;
using Microsoft.Extensions.Logging;

namespace InterviewCoach.Infrastructure.Ai;

public sealed class GeminiProvider(
    HttpClient http,
    GeminiOptions options,
    IUsageLedger ledger,
    IAiConsentReader consent,
    IAiBudgetGuard budget,
    IGeminiCredentialProvider credentials,
    TimeProvider clock,
    ILogger<GeminiProvider> logger) : IGenerativeAIProvider
{
    private const string BaseUrl = "https://generativelanguage.googleapis.com";
    private const int MaxRetries = 3;

    private const string RepairInstruction =
        "Your previous response was not valid JSON for the schema. Return only valid JSON that matches the schema.";

    private static readonly TimeSpan[] Backoff =
    [
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(4),
    ];

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    // Json.Schema registers schemas by $id. Rebuilding the same $id crashes the second call, so
    // compile each schema once; a local registry keeps unrelated schemas from colliding.
    private static readonly ConcurrentDictionary<string, Lazy<JsonSchema>> Schemas = new();

    public async Task<StructuredResult<T>> GenerateStructuredAsync<T>(
        StructuredRequest request,
        CancellationToken cancellationToken)
    {
        if (await consent.GetStateAsync(cancellationToken) != AiConsentState.Current)
        {
            throw new AiConsentRequiredException();
        }

        var credential = await credentials.ResolveAsync(cancellationToken);
        await budget.EnsureCanSpendAsync(request.InterviewId, cancellationToken);

        var modelId = ModelId(request.TaskAlias);
        var schema = Schemas
            .GetOrAdd(
                request.ResponseJsonSchema,
                static text => new Lazy<JsonSchema>(() =>
                    JsonSchema.FromText(text, new BuildOptions { SchemaRegistry = new SchemaRegistry() })))
            .Value;
        var attempts = 0;
        var retries = 0;
        var repair = false;

        while (true)
        {
            attempts++;
            var attempt = attempts;

            (HttpStatusCode Status, string Body, string? RetryAfter)? response;
            try
            {
                response = await SendAsync(modelId, credential.ApiKey, request, repair, cancellationToken);
            }
            catch (HttpRequestException)
            {
                response = null;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // A timeout, not the caller's token.
                response = null;
            }

            if (response is { } done && ReadUsage(done.Body) is { } usage)
            {
                await RecordAsync(
                    $"{request.OperationId}#{attempt}",
                    request.TaskAlias,
                    modelId,
                    usage,
                    cancellationToken);
            }

            if (response is { } outcome && (int)outcome.Status is >= 200 and < 300)
            {
                if (TryParse<T>(outcome.Body, schema, out var value))
                {
                    return new StructuredResult<T>(value!, modelId, attempts);
                }

                if (repair)
                {
                    throw new AiOutputInvalidException();
                }

                repair = true;
                continue;
            }

            if (response is { } failed)
            {
                var info = GeminiErrorClassifier.Classify(failed.Status, failed.Body, failed.RetryAfter);
                switch (info.Kind)
                {
                    case GeminiErrorKind.BillingRequired:
                        throw new AiBillingRequiredException();
                    case GeminiErrorKind.KeyInvalid:
                        await credentials.MarkInvalidAsync(credential, cancellationToken);
                        throw new AiKeyInvalidException();
                    case GeminiErrorKind.FreeTierQuota:
                        await credentials.RecordTierAsync(credential, KeyTiers.Free, cancellationToken);
                        throw new AiFreeTierQuotaException(info.RetryAfterSeconds ?? 60);
                    case GeminiErrorKind.RateLimited:
                        if (info.Tier is not null)
                        {
                            await credentials.RecordTierAsync(credential, info.Tier, cancellationToken);
                        }

                        throw new AiRateLimitException(info.RetryAfterSeconds ?? 60);
                    case GeminiErrorKind.QuotaExceeded:
                        if (info.Tier is not null)
                        {
                            await credentials.RecordTierAsync(credential, info.Tier, cancellationToken);
                        }

                        throw new AiQuotaExceededException(info.RetryAfterSeconds ?? 60);
                    case GeminiErrorKind.ProviderError:
                        throw new AiProviderException();
                    case GeminiErrorKind.Transient:
                        break;
                }
            }

            if (retries == MaxRetries)
            {
                throw new AiProviderUnavailableException();
            }

            await Task.Delay(Backoff[retries], clock, cancellationToken);
            retries++;
        }
    }

    private string ModelId(string taskAlias) => taskAlias switch
    {
        TaskAliases.TextEconomy => options.EconomyModelId,
        TaskAliases.TextReasoning => options.ReasoningModelId,
        _ => throw new ArgumentOutOfRangeException(nameof(taskAlias), taskAlias, "Unknown task alias."),
    };

    private async Task<(HttpStatusCode Status, string Body, string? RetryAfter)> SendAsync(
        string modelId,
        string apiKey,
        StructuredRequest request,
        bool repair,
        CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(
            HttpMethod.Post,
            $"{BaseUrl}/{options.ApiVersion}/models/{modelId}:generateContent")
        {
            Content = new StringContent(BuildBody(request, repair), Encoding.UTF8, "application/json"),
        };
        message.Headers.Add("x-goog-api-key", apiKey);

        using var response = await http.SendAsync(message, cancellationToken);
        var retryAfter = response.Headers.RetryAfter?.Delta?.TotalSeconds.ToString(
            System.Globalization.CultureInfo.InvariantCulture);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(cancellationToken), retryAfter);
    }

    private static string BuildBody(StructuredRequest request, bool repair)
    {
        var parts = new JsonArray { new JsonObject { ["text"] = request.UserContent } };
        if (repair)
        {
            parts.Add(new JsonObject { ["text"] = RepairInstruction });
        }

        var body = new JsonObject
        {
            ["systemInstruction"] = new JsonObject
            {
                ["parts"] = new JsonArray(new JsonObject { ["text"] = request.SystemInstruction }),
            },
            ["contents"] = new JsonArray(new JsonObject
            {
                ["role"] = "user",
                ["parts"] = parts,
            }),
            ["generationConfig"] = new JsonObject
            {
                ["responseMimeType"] = "application/json",
                ["responseJsonSchema"] = JsonNode.Parse(request.ResponseJsonSchema),
            },
        };

        return body.ToJsonString();
    }

    private static Usage? ReadUsage(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            if (!document.RootElement.TryGetProperty("usageMetadata", out var metadata))
            {
                return null;
            }

            return new Usage(
                Count(metadata, "promptTokenCount"),
                Count(metadata, "candidatesTokenCount"),
                Count(metadata, "thoughtsTokenCount"),
                metadata.GetRawText());
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static long Count(JsonElement metadata, string name) =>
        metadata.TryGetProperty(name, out var value) && value.TryGetInt64(out var count) ? count : 0;

    private static bool TryParse<T>(string body, JsonSchema schema, out T? value)
    {
        value = default;

        if (!TryExtractText(body, out var text))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            if (!schema.Evaluate(document.RootElement, new EvaluationOptions { OutputFormat = OutputFormat.List }).IsValid)
            {
                return false;
            }

            value = JsonSerializer.Deserialize<T>(text, JsonOptions);
            return value is not null;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryExtractText(string body, out string text)
    {
        text = string.Empty;

        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("candidates", out var candidates)
                && candidates.ValueKind == JsonValueKind.Array
                && candidates.GetArrayLength() > 0
                && candidates[0].TryGetProperty("content", out var content)
                && content.TryGetProperty("parts", out var parts)
                && parts.ValueKind == JsonValueKind.Array
                && parts.GetArrayLength() > 0
                && parts[0].TryGetProperty("text", out var value)
                && value.GetString() is { } result)
            {
                text = result;
                return true;
            }

            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private async Task RecordAsync(
        string operationId,
        string taskAlias,
        string modelId,
        Usage usage,
        CancellationToken cancellationToken)
    {
        try
        {
            await ledger.RecordAsync(
                new UsageRecord(
                    operationId,
                    taskAlias,
                    modelId,
                    usage.InputTokens,
                    usage.OutputTokens,
                    usage.ThinkingTokens,
                    usage.Raw),
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            // R32: the AI result is still returned, and the row can be reconciled by hand from these counts.
            logger.LogError(
                "Usage ledger write failed for {OperationId} ({TaskAlias}, {ModelId}): input {InputTokens}, output {OutputTokens}, thinking {ThinkingTokens}.",
                operationId,
                taskAlias,
                modelId,
                usage.InputTokens,
                usage.OutputTokens,
                usage.ThinkingTokens);
        }
    }

    private sealed record Usage(long InputTokens, long OutputTokens, long ThinkingTokens, string Raw);
}
