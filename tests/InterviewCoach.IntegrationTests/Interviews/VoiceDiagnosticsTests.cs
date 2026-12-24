using System.Net;
using System.Text.Json;
using InterviewCoach.IntegrationTests.Infrastructure;

namespace InterviewCoach.IntegrationTests.Interviews;

[Collection("api-voice")]
public sealed class VoiceDiagnosticsTests(ApiFactory factory)
{
    private static readonly Guid InterviewId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task Unauthenticated_ingest_is_401()
    {
        using var host = factory.WithVoiceLog(new RecordingVoiceEventLog());
        using var client = host.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/voice-diagnostics/events",
            null,
            new { events = Array.Empty<object>() });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Ingest_without_antiforgery_token_is_400()
    {
        var log = new RecordingVoiceEventLog();
        using var host = factory.WithVoiceLog(log);
        var (client, _) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/voice-diagnostics/events",
            null,
            ValidBody(1));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(log.Events);
    }

    [Fact]
    public async Task Ingest_accepts_a_valid_batch_into_the_flat_log()
    {
        var log = new RecordingVoiceEventLog();
        using var host = factory.WithVoiceLog(log);
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/voice-diagnostics/events",
            token,
            ValidBody(2));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(2, log.Events.Count);
        var first = log.Events[0];
        Assert.Equal("client", first.Source);
        Assert.Equal("voice.client.socket.closed", first.EventName);
        Assert.Equal("warning", first.Level);
        Assert.Equal(InterviewId, first.Fields.GetProperty("interviewId").GetGuid());
        Assert.Equal("conn-1", first.Fields.GetProperty("connectionId").GetString());
        Assert.Equal(1006, first.Fields.GetProperty("closeCode").GetInt32());
        Assert.Equal("build-1", first.Fields.GetProperty("appVersion").GetString());
    }

    [Fact]
    public async Task Oversized_payload_is_204_and_logs_an_aggregate_drop()
    {
        var log = new RecordingVoiceEventLog();
        using var host = factory.WithVoiceLog(log);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var oversized = new string('x', 66 * 1024);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/voice-diagnostics/events")
        {
            Content = new StringContent(oversized, System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("X-CSRF-TOKEN", token);
        var response = await client.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var dropped = Assert.Single(log.Events);
        Assert.Equal("voice.api.client_events.dropped", dropped.EventName);
        Assert.Equal("payload_too_large", dropped.Fields.GetProperty("reason").GetString());
    }

    private static object ValidBody(int count) => new
    {
        events = Enumerable.Range(0, count).Select(_ => new
        {
            schemaVersion = 1,
            appVersion = "build-1",
            ts = "2026-12-15T10:00:00Z",
            level = "warning",
            source = "client",
            @event = "voice.client.socket.closed",
            interviewId = InterviewId,
            connectionId = "conn-1",
            attempt = 1,
            closeCode = 1006,
            reason = "abnormal",
            setupComplete = false,
        }),
    };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;
}
