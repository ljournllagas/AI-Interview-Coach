using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Settings;
using InterviewCoach.Infrastructure.Ai;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace InterviewCoach.IntegrationTests.Infrastructure;

/// <summary>Intercepts the real GeminiProvider / GeminiLiveTokenIssuer HTTP boundary.</summary>
public sealed class FakeGeminiHttpHandler : HttpMessageHandler
{
    public sealed record Call(string Url, string? ApiKey, string Body);

    public ConcurrentQueue<Call> Calls { get; } = new();

    public Func<HttpRequestMessage, string, HttpResponseMessage> Respond { get; set; } =
        (_, _) => Json(HttpStatusCode.OK, """{"name":"auth_tokens/fake-token"}""");

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var apiKey = request.Headers.TryGetValues("x-goog-api-key", out var values)
            ? string.Join(",", values)
            : null;
        Calls.Enqueue(new Call(request.RequestUri?.ToString() ?? string.Empty, apiKey, body));
        return Respond(request, body);
    }

    public static HttpResponseMessage Json(HttpStatusCode status, string body, string? retryAfter = null)
    {
        var response = new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        if (retryAfter is not null)
        {
            response.Headers.TryAddWithoutValidation("Retry-After", retryAfter);
        }

        return response;
    }

    public static string ModelReply(string json, int promptTokens = 10, int outputTokens = 5) =>
        JsonSerializer.Serialize(new
        {
            candidates = new[] { new { content = new { parts = new[] { new { text = json } } } } },
            usageMetadata = new { promptTokenCount = promptTokens, candidatesTokenCount = outputTokens },
        });

    public static string FreeTierQuotaBody(int retryAfterSeconds = 42) =>
        JsonSerializer.Serialize(new
        {
            error = new
            {
                code = 429,
                status = "RESOURCE_EXHAUSTED",
                details = new object[]
                {
                    new { reason = "RATE_LIMIT_EXCEEDED", quotaId = "generate_content_free_tier_requests, PerMinute" },
                    new Dictionary<string, string>
                    {
                        ["@type"] = "type.googleapis.com/google.rpc.RetryInfo",
                        ["retryDelay"] = $"{retryAfterSeconds}s",
                    },
                },
            },
        });
}

public static class GeminiTestHostExtensions
{
    public static Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> WithGeminiTestBoundary(
        this ApiFactory factory,
        FakeGeminiHttpHandler handler,
        IGeminiKeyVerifier? verifier = null,
        params (string Key, string? Value)[] config)
    {
        var host = factory.WithConfig(config).WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                if (verifier is not null)
                {
                    services.RemoveAll<IGeminiKeyVerifier>();
                    services.AddSingleton(verifier);
                }

                services.AddHttpClient<IGenerativeAIProvider, GeminiProvider>()
                    .ConfigurePrimaryHttpMessageHandler(() => handler);
                services.AddHttpClient<ILiveTokenIssuer, GeminiLiveTokenIssuer>()
                    .ConfigurePrimaryHttpMessageHandler(() => handler);
            }));
        return host;
    }
}
