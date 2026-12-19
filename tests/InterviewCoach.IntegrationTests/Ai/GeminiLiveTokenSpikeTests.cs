using System.Net.WebSockets;
using System.Text;
using InterviewCoach.Application.Ai;
using InterviewCoach.Infrastructure.Ai;

namespace InterviewCoach.IntegrationTests.Ai;

// Opt-in live spike: set GEMINI_LIVE=1 with Gemini__ApiKey (and optionally Gemini__LiveModelId / Gemini__ApiVersion).
public sealed class GeminiLiveTokenSpikeTests
{
    [Fact]
    public async Task Locked_token_connects_and_resumes_with_handle()
    {
        Assert.SkipUnless(
            Environment.GetEnvironmentVariable("GEMINI_LIVE") == "1",
            "Live Gemini spike. Set GEMINI_LIVE=1 and the Gemini__ApiKey environment variable.");

        var ct = TestContext.Current.CancellationToken;
        var apiKey = Environment.GetEnvironmentVariable("Gemini__ApiKey")!;
        var apiVersion = Environment.GetEnvironmentVariable("Gemini__ApiVersion") is { Length: > 0 } version
            ? version
            : "v1beta";
        var modelId = Environment.GetEnvironmentVariable("Gemini__LiveModelId") is { Length: > 0 } live
            ? live
            : "gemini-4-live";

        var options = new GeminiOptions { ApiKey = apiKey, ApiVersion = apiVersion, LiveModelId = modelId };
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        var issuer = new GeminiLiveTokenIssuer(http, options, new FixedCredentialProvider(apiKey), TimeProvider.System);
        var request = new LiveTokenRequest(Guid.NewGuid(), modelId, "You are conducting a spoken practice interview. Ask one question at a time.");

        var token = await issuer.IssueAsync(request, ct);
        Assert.False(string.IsNullOrWhiteSpace(token.Token));

        var (handle, _) = await ConnectAsync(Url(apiVersion, token.Token), """{"setup":{}}""", ct);
        Assert.False(string.IsNullOrWhiteSpace(handle));

        var second = await issuer.IssueAsync(request, ct);
        var setup = "{\"setup\":{\"sessionResumption\":{\"handle\":\"" + handle + "\"}}}";
        var (_, complete) = await ConnectAsync(Url(apiVersion, second.Token), setup, ct);
        Assert.True(complete);
    }

    private static string Url(string apiVersion, string token) =>
        $"wss://generativelanguage.googleapis.com/ws/google.ai.generativelanguage.{apiVersion}.GenerativeService.BidiGenerateContentConstrained?access_token={token}";

    private static async Task<(string? Handle, bool SetupComplete)> ConnectAsync(string url, string setup, CancellationToken ct)
    {
        using var socket = new ClientWebSocket();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        await socket.ConnectAsync(new Uri(url), timeout.Token);
        await socket.SendAsync(Encoding.UTF8.GetBytes(setup), WebSocketMessageType.Text, true, timeout.Token);

        string? handle = null;
        var buffer = new byte[16 * 1024];
        var deadline = DateTimeOffset.UtcNow.AddSeconds(20);
        while (DateTimeOffset.UtcNow < deadline)
        {
            var result = await socket.ReceiveAsync(buffer, timeout.Token);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                break;
            }

            var text = Encoding.UTF8.GetString(buffer.AsSpan(0, result.Count));
            if (text.Contains("newHandle", StringComparison.Ordinal))
            {
                handle = ExtractHandle(text);
            }

            if (text.Contains("setupComplete", StringComparison.Ordinal))
            {
                return (handle, true);
            }
        }

        return (handle, false);
    }

    private static string? ExtractHandle(string text)
    {
        var handleAt = text.IndexOf("newHandle", StringComparison.Ordinal);
        if (handleAt < 0)
        {
            return null;
        }

        var colon = text.IndexOf(":\"", handleAt, StringComparison.Ordinal);
        if (colon < 0)
        {
            return null;
        }

        var start = colon + 1;
        var end = text.IndexOf('"', start + 1);
        return end > start + 1 ? text[(start + 1)..end] : null;
    }
    private sealed class FixedCredentialProvider(string apiKey) : IGeminiCredentialProvider
    {
        public Task<AiCredential> ResolveAsync(CancellationToken ct) =>
            Task.FromResult(new AiCredential(Guid.NewGuid(), apiKey, InterviewCoach.Domain.Users.KeySources.Personal, InterviewCoach.Domain.Users.KeyTiers.Unknown));

        public Task MarkInvalidAsync(AiCredential credential, CancellationToken ct) => Task.CompletedTask;

        public Task RecordTierAsync(AiCredential credential, string tier, CancellationToken ct) => Task.CompletedTask;
    }
}
