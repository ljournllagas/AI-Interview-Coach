using System.Net;
using System.Text.Json;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Interviews;

[Collection("api-voice")]
public sealed class LiveUsageTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private const string ProfileKey = "dotnet-backend-engineer";

    [Fact]
    public async Task Batch_with_usage_writes_one_ledger_row()
    {
        var (client, token, id) = await ActiveVoiceAsync();
        var usageId = Guid.NewGuid().ToString();

        var response = await PostSegments(client, token, id, Batch(
            [Seg("output", 1, 1, "Question?", final: true)],
            Usage(usageId, 1500, 750)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = Factory.CreateDbContext();
        var row = await db.AiUsageLedger.AsNoTracking()
            .SingleAsync(entry => entry.OperationId == $"interview:{id}:live:{usageId}", Ct);
        Assert.Equal("gemini.live.voice", row.TaskAlias);
        Assert.Equal("test-live", row.ModelId);
        Assert.Equal(1500, row.InputTokens);
        Assert.Equal(750, row.OutputTokens);
        Assert.True(row.EstimatedCostPhp > 0);
        Assert.Equal(0.7628m, row.EstimatedCostPhp);
    }

    [Fact]
    public async Task Replaying_usage_id_writes_nothing_new()
    {
        var (client, token, id) = await ActiveVoiceAsync();
        var usageId = Guid.NewGuid().ToString();
        var batch = Batch([Seg("output", 1, 1, "Question?", final: true)], Usage(usageId, 1500, 750));

        await PostSegments(client, token, id, batch);
        await PostSegments(client, token, id, batch);

        await using var db = Factory.CreateDbContext();
        Assert.Equal(1, await db.AiUsageLedger.CountAsync(
            entry => entry.OperationId == $"interview:{id}:live:{usageId}", Ct));
    }

    [Fact]
    public async Task Zero_and_negative_counts_write_nothing_or_clamp()
    {
        var (client, token, id) = await ActiveVoiceAsync();

        await PostSegments(client, token, id, Batch(
            [Seg("output", 1, 1, "Question?", final: true)],
            Usage(Guid.NewGuid().ToString(), 0, 0)));
        await PostSegments(client, token, id, Batch(
            [Seg("output", 1, 2, "More?", final: true)],
            Usage(Guid.NewGuid().ToString(), -100, -5)));
        var clampedId = Guid.NewGuid().ToString();
        await PostSegments(client, token, id, Batch(
            [Seg("output", 1, 3, "Even more?", final: true)],
            Usage(clampedId, -50, 100)));

        await using var db = Factory.CreateDbContext();
        var rows = await db.AiUsageLedger.AsNoTracking()
            .Where(entry => entry.OperationId.StartsWith($"interview:{id}:live:"))
            .ToListAsync(Ct);
        var clamped = Assert.Single(rows);
        Assert.Equal($"interview:{id}:live:{clampedId}", clamped.OperationId);
        Assert.Equal(0, clamped.InputTokens);
        Assert.Equal(100, clamped.OutputTokens);
        Assert.True(clamped.EstimatedCostPhp >= 0);
    }

    [Fact]
    public async Task Two_usage_ids_write_two_rows()
    {
        var (client, token, id) = await ActiveVoiceAsync();
        var first = Guid.NewGuid().ToString();
        var second = Guid.NewGuid().ToString();

        await PostSegments(client, token, id, Batch(
            [Seg("output", 1, 1, "Question?", final: true)], Usage(first, 100, 100)));
        await PostSegments(client, token, id, Batch(
            [Seg("input", 1, 1, "Answer.", final: true)], Usage(second, 100, 100)));

        await using var db = Factory.CreateDbContext();
        Assert.Equal(2, await db.AiUsageLedger.CountAsync(
            entry => entry.OperationId.StartsWith($"interview:{id}:live:"), Ct));
    }

    [Fact]
    public async Task Live_usage_over_reservation_pauses_with_budget_reason()
    {
        var (client, token, id) = await ActiveVoiceAsync();

        var response = await PostSegments(client, token, id, Batch(
            [Seg("output", 1, 1, "Question?", final: true)],
            Usage(Guid.NewGuid().ToString(), 10_000_000, 0)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("paused", body.GetProperty("envelope").GetProperty("interview").GetProperty("status").GetString());
        Assert.Equal("budget", body.GetProperty("envelope").GetProperty("interview").GetProperty("pausedReason").GetString());
    }

    [Fact]
    public async Task Live_row_counts_in_bootstrap_spent()
    {
        var (client, token, id) = await ActiveVoiceAsync();
        await PostSegments(client, token, id, Batch(
            [Seg("output", 1, 1, "Question?", final: true)],
            Usage(Guid.NewGuid().ToString(), 1500, 750)));

        var bootstrap = await ApiClient.ReadJson(
            await client.GetAsync("/api/v1/bootstrap", Ct));

        Assert.Equal(0.7628m, bootstrap.GetProperty("budget").GetProperty("spentPhp").GetDecimal());
    }

    private async Task<(HttpClient Client, string Token, Guid Id)> ActiveVoiceAsync()
    {
        await using (var db = Factory.CreateDbContext())
        {
            var settings = await db.AppSettings.SingleAsync(Ct);
            settings.VoiceConsentAt = DateTimeOffset.UtcNow;
            settings.VoiceConsentVersion = "2026-12-19-user-keys";
            settings.VoiceConsentWithdrawnAt = null;
            await db.SaveChangesAsync(Ct);
        }

        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => new InterviewCoach.Application.Interviews.EvaluationModel(
            [new InterviewCoach.Application.Interviews.EvaluationDimensionModel("technical_accuracy", "Model Name", 8m, true, "evidence")],
            ["a strength"], ["a weakness"], "a better answer",
            new InterviewCoach.Application.Interviews.EvaluationDirectiveModel("none", null, null));
        // Not disposed: the returned client must outlive this helper.
        var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/interviews", token, new
        {
            careerProfileKey = ProfileKey,
            targetLevel = "mid",
            mode = "interview",
            channel = "voice",
            durationLimitMinutes = 30,
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await ApiClient.ReadJson(created)).GetProperty("interview").GetProperty("id").GetGuid();
        var started = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/start", token, null);
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        return (client, token, id);
    }

    private static async Task<HttpResponseMessage> PostSegments(HttpClient client, string token, Guid id, object body) =>
        await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/transcript-segments", token, body);

    private static object Usage(string usageId, long input, long output) => new
    {
        usageId,
        inputTokens = input,
        outputTokens = output,
    };

    private static object Batch(object[] segments, object? usage = null) => new Dictionary<string, object?>
    {
        ["segments"] = segments,
        ["usage"] = usage,
    };

    private static Dictionary<string, object?> Seg(string direction, int turnIndex, int sequence, string text, bool final) => new()
    {
        ["segmentId"] = Guid.NewGuid().ToString(),
        ["turnIndex"] = turnIndex,
        ["direction"] = direction,
        ["sequence"] = sequence,
        ["text"] = text,
        ["final"] = final,
    };
}

