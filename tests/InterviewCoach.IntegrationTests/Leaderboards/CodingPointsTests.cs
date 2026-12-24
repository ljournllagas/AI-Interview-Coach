using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Leaderboards;
using InterviewCoach.Domain.Leaderboards;
using InterviewCoach.IntegrationTests.Infrastructure;
using InterviewCoach.IntegrationTests.Interviews;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace InterviewCoach.IntegrationTests.Leaderboards;

[Collection("api")]
public sealed class CodingPointsTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private const string Challenge = "keyset-page-filter";

    private sealed class FakeRunner : ICodeExecutionRunner
    {
        public bool Passes { get; set; } = true;

        public Task<CodeExecutionResult> RunAsync(CodeExecutionRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(Passes
                ? new CodeExecutionResult(CodeExecutionStatus.Passed, 4, 4, [], null, null, false)
                : new CodeExecutionResult(CodeExecutionStatus.Failed, 2, 4, [], null, null, false));
    }

    private static async Task<JsonElement> SubmitAsync(HttpClient client, string token)
    {
        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/coding-attempts", token, new { challengeKey = Challenge, code = "x = 1" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static async Task OpenSolutionAsync(HttpClient client) =>
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync($"/api/v1/coding-challenges/{Challenge}/solution", Ct)).StatusCode);

    private static void AssertPoints(JsonElement attempt, int earned, string? reason, string? newTier = null)
    {
        var points = attempt.GetProperty("signalPoints");
        Assert.Equal(earned, points.GetProperty("earned").GetInt32());
        Assert.Equal(reason, points.GetProperty("reason").GetString());
        Assert.Equal(newTier, points.GetProperty("newTier").GetString());
    }

    private async Task<List<ScoreEvent>> EventsAsync()
    {
        await using var db = Factory.CreateDbContext();
        return await db.ScoreEvents.IgnoreQueryFilters().AsNoTracking().ToListAsync(Ct);
    }

    private async Task<List<CodingSolutionOpen>> OpensAsync()
    {
        await using var db = Factory.CreateDbContext();
        return await db.CodingSolutionOpens.IgnoreQueryFilters().AsNoTracking().ToListAsync(Ct);
    }

    [Fact]
    public async Task Pass_earns_10_points()
    {
        using var host = Factory.WithCodingRunner(new FakeRunner());
        var (client, token) = await ApiClient.SignedInAsync(host);

        var attempt = await SubmitAsync(client, token);

        AssertPoints(attempt, 10, null);
        var row = Assert.Single(await EventsAsync());
        Assert.Equal((10, "coding_pass", Challenge), (row.Points, row.Source, row.SourceKey));
        Assert.Equal(LeaderboardRules.WeekStart(row.EarnedAt), row.WeekStart);

        var read = await ApiClient.ReadJson(
            await client.GetAsync($"/api/v1/coding-attempts/{attempt.GetProperty("id").GetGuid()}", Ct));
        AssertPoints(read, 10, null);
    }

    [Fact]
    public async Task Second_pass_earns_0()
    {
        using var host = Factory.WithCodingRunner(new FakeRunner());
        var (client, token) = await ApiClient.SignedInAsync(host);
        await SubmitAsync(client, token);

        AssertPoints(await SubmitAsync(client, token), 0, "already_earned");
        Assert.Single(await EventsAsync());
    }

    [Fact]
    public async Task Open_solution_then_pass()
    {
        var runner = new FakeRunner { Passes = false };
        using var host = Factory.WithCodingRunner(runner);
        var (client, token) = await ApiClient.SignedInAsync(host);
        await SubmitAsync(client, token);
        await OpenSolutionAsync(client);
        runner.Passes = true;

        AssertPoints(await SubmitAsync(client, token), 0, "solution_opened");
        Assert.Empty(await EventsAsync());
    }

    [Fact]
    public async Task Pass_then_open_keeps_10()
    {
        using var host = Factory.WithCodingRunner(new FakeRunner());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var attempt = await SubmitAsync(client, token);
        await OpenSolutionAsync(client);

        Assert.Single(await EventsAsync());
        Assert.Empty(await OpensAsync());
        var read = await ApiClient.ReadJson(
            await client.GetAsync($"/api/v1/coding-attempts/{attempt.GetProperty("id").GetGuid()}", Ct));
        AssertPoints(read, 10, null);
    }

    [Fact]
    public async Task Failed_attempt_has_no_signalPoints()
    {
        using var host = Factory.WithCodingRunner(new FakeRunner { Passes = false });
        var (client, token) = await ApiClient.SignedInAsync(host);

        var attempt = await SubmitAsync(client, token);

        Assert.Equal(JsonValueKind.Null, attempt.GetProperty("signalPoints").ValueKind);
        Assert.Empty(await EventsAsync());
    }

    [Fact]
    public async Task Later_open_keeps_first_time()
    {
        using var host = Factory.WithCodingRunner(new FakeRunner { Passes = false });
        var (client, token) = await ApiClient.SignedInAsync(host);
        await SubmitAsync(client, token);
        await OpenSolutionAsync(client);
        var first = Assert.Single(await OpensAsync()).FirstViewedAt;

        await OpenSolutionAsync(client);

        Assert.Equal(first, Assert.Single(await OpensAsync()).FirstViewedAt);
    }

    [Fact]
    public async Task Event_write_failure_saves_attempt()
    {
        var logs = new CapturingLoggerProvider();
        using var host = Factory.WithCodingRunner(new FakeRunner())
            .WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        var (client, token) = await ApiClient.SignedInAsync(host);
        await using var db = Factory.CreateDbContext();
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE score_events ADD CONSTRAINT tmp_fail CHECK (false) NOT VALID", Ct);
        try
        {
            var attempt = await SubmitAsync(client, token);

            Assert.Equal(JsonValueKind.Null, attempt.GetProperty("signalPoints").ValueKind);
            Assert.Equal(1, await db.CodingAttempts.IgnoreQueryFilters().CountAsync(Ct));
            Assert.Empty(await EventsAsync());
            // The whole message: no challenge key, code or database text.
            Assert.Contains("A coding_pass score event was not saved (23514).", logs.Messages);
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE score_events DROP CONSTRAINT tmp_fail", CancellationToken.None);
        }
    }

    [Fact]
    public async Task Eighth_pass_reports_Silver()
    {
        var runner = new FakeRunner { Passes = false };
        using var host = Factory.WithCodingRunner(runner);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var seedAttempt = await SubmitAsync(client, token);
        await using (var lookup = Factory.CreateDbContext())
        {
            var userId = await lookup.CodingAttempts.IgnoreQueryFilters().Select(row => row.UserId).SingleAsync(Ct);
            await using var db = Factory.CreateDbContextForUser(userId);
            var earlier = DateTimeOffset.UtcNow.AddDays(-30);
            db.ScoreEvents.AddRange(Enumerable.Range(1, 7).Select(index => new ScoreEvent
            {
                Id = Guid.NewGuid(),
                CareerProfileKey = seedAttempt.GetProperty("careerProfileKey").GetString()!,
                Source = "coding_pass",
                SourceKey = $"seed-{index}",
                Points = 10,
                WeekStart = DateOnly.FromDateTime(earlier.UtcDateTime),
                EarnedAt = earlier.AddMinutes(index),
            }));
            await db.SaveChangesAsync(Ct);
        }

        runner.Passes = true;

        AssertPoints(await SubmitAsync(client, token), 10, null, "Silver");
    }
}
