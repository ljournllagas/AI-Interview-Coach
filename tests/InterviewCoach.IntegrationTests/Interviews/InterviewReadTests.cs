using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Interviews;

[Collection("api-interviews")]
public sealed class InterviewReadTests(ApiFactory factory) : InterviewTestBase(factory)
{
    [Fact]
    public async Task List_returns_newest_first_with_the_summary_shape()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var createdId = IdOf(await ApiClient.ReadJson(
            await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/interviews", token, Body())));
        await ExecuteAsync(
            $"UPDATE interviews SET created_at = {DateTimeOffset.UtcNow.AddMinutes(-5)} WHERE id = {createdId}");

        Guid seededId;
        await using (var db = Factory.CreateDbContext())
        {
            seededId = (await SeedInterviewAsync(db, InterviewStatuses.Ended)).Id;
        }

        var list = await ApiClient.ReadJson(await client.GetAsync("/api/v1/interviews", Ct));

        var ids = list.EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToList();
        Assert.Equal([seededId, createdId], ids);

        var item = list.EnumerateArray().Single(entry => entry.GetProperty("id").GetGuid() == createdId);
        Assert.Equal(InterviewStatuses.Ready, item.GetProperty("status").GetString());
        Assert.Equal("dotnet-backend-engineer", item.GetProperty("careerProfileKey").GetString());
        Assert.Equal("junior", item.GetProperty("targetLevel").GetString());
        Assert.Equal("interview", item.GetProperty("mode").GetString());
        Assert.Equal("text", item.GetProperty("channel").GetString());
        Assert.Equal(30, item.GetProperty("durationLimitMinutes").GetInt32());
        Assert.Equal(0, item.GetProperty("activeSeconds").GetInt32());
        Assert.Equal(JsonValueKind.String, item.GetProperty("createdAt").ValueKind);
        Assert.Equal(JsonValueKind.String, item.GetProperty("updatedAt").ValueKind);
        Assert.False(item.TryGetProperty("coverage", out _));
    }

    [Fact]
    public async Task Detail_returns_only_the_coverage_summary_of_the_plan()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = IdOf(await ApiClient.ReadJson(
            await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/interviews", token, Body())));

        var detail = await ApiClient.ReadJson(await client.GetAsync($"/api/v1/interviews/{id}", Ct));

        Assert.Equal(id, detail.GetProperty("id").GetGuid());
        Assert.Equal("junior", detail.GetProperty("startingLevel").GetString());
        Assert.Equal(1.25m, detail.GetProperty("reservationPhp").GetDecimal());
        var coverage = detail.GetProperty("coverage").EnumerateArray().ToList();
        Assert.NotEmpty(coverage);
        var first = coverage[0];
        Assert.False(string.IsNullOrEmpty(first.GetProperty("competencyKey").GetString()));
        Assert.False(string.IsNullOrEmpty(first.GetProperty("displayName").GetString()));
        Assert.True(first.GetProperty("minutes").GetInt32() > 0);
        Assert.Equal(1m, coverage.Sum(entry => entry.GetProperty("weight").GetDecimal()), 6);
        Assert.False(first.TryGetProperty("objective", out _));
        Assert.False(first.TryGetProperty("scenarioSeeds", out _));
        Assert.False(detail.TryGetProperty("plan", out _));
        Assert.False(detail.TryGetProperty("difficulty", out _));
    }

    [Fact]
    public async Task ReservationPhp_is_the_estimate_while_reserved_and_zero_after_release_or_reconcile()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var reconciledId = IdOf(await CreateAsync(client, token));
        Assert.Equal(1.25m, await ReservationPhpAsync(client, reconciledId));
        await ExecuteAsync(
            $"UPDATE interviews SET status = 'active', last_seen_at = now() WHERE id = {reconciledId}");
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(client, token, reconciledId, "complete")).StatusCode);
        Assert.Equal(0m, await ReservationPhpAsync(client, reconciledId));

        var releasedId = IdOf(await CreateAsync(client, token));
        Assert.Equal(1.25m, await ReservationPhpAsync(client, releasedId));
        await ExecuteAsync(
            $"UPDATE interviews SET status = 'active', last_seen_at = now() WHERE id = {releasedId}");
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(client, token, releasedId, "pause")).StatusCode);
        Assert.Equal(0m, await ReservationPhpAsync(client, releasedId));
    }

    [Fact]
    public async Task Unknown_id_is_404_INTERVIEW_NOT_FOUND_on_every_route()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var unknown = Guid.NewGuid();

        var get = await client.GetAsync($"/api/v1/interviews/{unknown}", Ct);
        await AssertNotFoundAsync(get);

        foreach (var action in new[] { "pause", "resume", "complete", "abandon", "heartbeat" })
        {
            await AssertNotFoundAsync(await PostAsync(client, token, unknown, action));
        }
    }

    private static async Task AssertNotFoundAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("INTERVIEW_NOT_FOUND", body.GetProperty("code").GetString());
        Assert.Equal("Interview not found.", body.GetProperty("detail").GetString());
    }

    private async Task<decimal> ReservationPhpAsync(HttpClient client, Guid id) =>
        (await ApiClient.ReadJson(await client.GetAsync($"/api/v1/interviews/{id}", Ct)))
        .GetProperty("reservationPhp")
        .GetDecimal();

    private async Task<JsonElement> CreateAsync(HttpClient client, string token) =>
        await ApiClient.ReadJson(
            await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/interviews", token, Body()));

    private static Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string token,
        Guid id,
        string action) =>
        ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/{action}", token, null);

    private async Task ExecuteAsync(FormattableString sql)
    {
        await using var db = Factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(sql, Ct);
    }

    private static Guid IdOf(JsonElement created) =>
        created.GetProperty("interview").GetProperty("id").GetGuid();

    private static object Body() => new
    {
        careerProfileKey = "dotnet-backend-engineer",
        // Junior plans have no behavioral round, so the provider writes the opening question.
        targetLevel = "junior",
        mode = "interview",
        channel = "text",
    };
}
