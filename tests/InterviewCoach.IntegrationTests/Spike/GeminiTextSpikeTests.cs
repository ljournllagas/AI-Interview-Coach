using System.Net.Http.Json;
using System.Text.Json;

namespace InterviewCoach.IntegrationTests.Spike;

public sealed class GeminiTextSpikeTests
{
    [Fact]
    public async Task Structured_output_per_alias()
    {
        Assert.SkipUnless(
            Environment.GetEnvironmentVariable("GEMINI_LIVE") == "1",
            "Live Gemini spike. Set GEMINI_LIVE=1 and the Gemini__ApiKey, Gemini__EconomyModelId and Gemini__ReasoningModelId environment variables.");

        var apiKey = RequireEnvironment("Gemini__ApiKey");
        var apiVersion = Environment.GetEnvironmentVariable("Gemini__ApiVersion") is { Length: > 0 } version
            ? version
            : "v1beta";

        var aliases = new (string Alias, string ModelId)[]
        {
            ("gemini.text.economy", RequireEnvironment("Gemini__EconomyModelId")),
            ("gemini.text.reasoning", RequireEnvironment("Gemini__ReasoningModelId")),
        };

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };

        foreach (var (alias, modelId) in aliases)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                $"https://generativelanguage.googleapis.com/{apiVersion}/models/{modelId}:generateContent")
            {
                Content = JsonContent.Create(new
                {
                    contents = new[]
                    {
                        new { role = "user", parts = new[] { new { text = "Reply with ok true." } } },
                    },
                    generationConfig = new
                    {
                        responseMimeType = "application/json",
                        responseJsonSchema = new
                        {
                            type = "object",
                            properties = new { ok = new { type = "boolean" } },
                            required = new[] { "ok" },
                        },
                    },
                }),
            };
            request.Headers.Add("x-goog-api-key", apiKey);

            using var response = await http.SendAsync(request, TestContext.Current.CancellationToken);
            Assert.True(response.IsSuccessStatusCode, $"{alias} ({modelId}): HTTP {(int)response.StatusCode}");

            using var document = JsonDocument.Parse(
                await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

            var text = document.RootElement
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts")[0]
                .GetProperty("text")
                .GetString();

            using var output = JsonDocument.Parse(text!);
            var ok = output.RootElement.GetProperty("ok");
            Assert.True(ok.ValueKind is JsonValueKind.True or JsonValueKind.False, $"{alias} ({modelId}): no boolean ok");

            var usage = document.RootElement.GetProperty("usageMetadata");
            var promptTokens = usage.GetProperty("promptTokenCount").GetInt64();
            Assert.True(promptTokens > 0, $"{alias} ({modelId}): promptTokenCount was {promptTokens}");

            var candidatesTokens = usage.TryGetProperty("candidatesTokenCount", out var candidates)
                ? candidates.GetInt64()
                : 0;
            TestContext.Current.TestOutputHelper?.WriteLine(
                $"{alias} model={modelId} promptTokenCount={promptTokens} candidatesTokenCount={candidatesTokens}");
        }
    }

    private static string RequireEnvironment(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"Environment variable {name} is required for the live Gemini spike.");
}
