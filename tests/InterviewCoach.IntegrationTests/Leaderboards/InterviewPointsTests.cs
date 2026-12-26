using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.Leaderboards;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.IntegrationTests.Infrastructure;
using InterviewCoach.IntegrationTests.Interviews;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Leaderboards;

[Collection("api")]
public sealed class InterviewPointsTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private sealed record Session(FakeAiProvider Ai, HttpClient Client, string Token);

    private async Task<(IDisposable Host, Session Session)> StartAsync()
    {
        var ai = new FakeAiProvider { Respond = _ => new TurnModel("Next question?", false, "concept") };
        var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        return (host, new Session(ai, client, token));
    }

    // The overall is the weighted mean of the assessed dimensions; one dimension gives overall = score.
    private static void Scores(Session session, params (string Key, decimal Score)[] scores) =>
        session.Ai.RespondByOperation[FakeAiProvider.Operations.Report] = _ => new ReportModel(
            null,
            InterviewTargetLevels.Mid,
            scores.Select(score => new ReportDimensionModel(score.Key, null, score.Score, true, null, "Evidence.")).ToList(),
            [],
            [],
            "Practice more.",
            null,
            []);

    private static async Task<HttpResponseMessage> PostAsync(Session session, Guid id, string action) =>
        await ApiClient.SendAsync(
            session.Client, HttpMethod.Post, $"/api/v1/interviews/{id}/{action}", session.Token, null);

    private async Task<Guid> CreateAsync(
        Session session,
        int answered = 3,
        string mode = InterviewModes.Interview,
        string targetLevel = InterviewTargetLevels.Senior)
    {
        var body = await ApiClient.ReadJson(await ApiClient.SendAsync(
            session.Client,
            HttpMethod.Post,
            "/api/v1/interviews",
            session.Token,
            new { careerProfileKey = "dotnet-backend-engineer", targetLevel, mode, channel = InterviewChannels.Text }));
        var id = body.GetProperty("interview").GetProperty("id").GetGuid();

        await using var db = Factory.CreateDbContext();
        var userId = await db.Interviews.IgnoreQueryFilters().Where(row => row.Id == id).Select(row => row.UserId).SingleAsync(Ct);
        await using var mine = Factory.CreateDbContextForUser(userId);
        var now = DateTimeOffset.UtcNow;
        for (var sequence = 1; sequence <= answered; sequence++)
        {
            mine.InterviewTurns.Add(new InterviewTurn
            {
                Id = Guid.NewGuid(),
                InterviewId = id,
                Sequence = sequence,
                Question = $"Question {sequence}?",
                Answer = $"Answer {sequence}.",
                CompetencyKey = "dotnet.async-concurrency",
                QuestionType = "concept",
                CreatedAt = now,
                AnsweredAt = now,
            });
        }

        await mine.SaveChangesAsync(Ct);
        return id;
    }

    private static async Task<string?> CompleteAsync(Session session, Guid id)
    {
        var response = await PostAsync(session, id, "complete");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await ApiClient.ReadJson(response)).GetProperty("reportStatus").GetString();
    }

    private static async Task<JsonElement> ReportPointsAsync(Session session, Guid id)
    {
        var response = await session.Client.GetAsync($"/api/v1/interviews/{id}/report", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await ApiClient.ReadJson(response)).GetProperty("signalPoints");
    }

    private static void AssertPoints(JsonElement points, int earned, bool counted, string? newTier = null)
    {
        Assert.Equal(earned, points.GetProperty("earned").GetInt32());
        Assert.Equal(counted, points.GetProperty("counted").GetBoolean());
        Assert.Equal(newTier, points.GetProperty("newTier").GetString());
    }

    private async Task<List<ScoreEvent>> EventsAsync()
    {
        await using var db = Factory.CreateDbContext();
        return await db.ScoreEvents.IgnoreQueryFilters().AsNoTracking().ToListAsync(Ct);
    }

    private async Task<Interview> InterviewAsync(Guid id)
    {
        await using var db = Factory.CreateDbContext();
        return await db.Interviews.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.Id == id, Ct);
    }

    [Fact]
    public async Task Completed_report_earns_round_overall_times_10()
    {
        var (host, session) = await StartAsync();
        using var _ = host;
        // Weights 0.2 for 7, and 0.15 + 0.05 for 8: the overall is 7.5.
        Scores(session, ("practical_application", 7m), ("communication_clarity", 8m), ("confidence_delivery", 8m));
        var id = await CreateAsync(session);

        Assert.Equal("completed", await CompleteAsync(session, id));

        var row = Assert.Single(await EventsAsync());
        var interview = await InterviewAsync(id);
        Assert.Equal(75, row.Points);
        Assert.Equal("interview_report", row.Source);
        Assert.Equal(id.ToString(), row.SourceKey);
        Assert.Equal(id, row.InterviewId);
        Assert.Equal("senior", row.TargetLevel);
        Assert.Equal("dotnet-backend-engineer", row.CareerProfileKey);
        Assert.Equal(interview.EndedAt, row.EarnedAt);
        AssertPoints(await ReportPointsAsync(session, id), 75, true);
    }

    [Fact]
    public async Task A_finished_design_round_earns_points_as_a_standard_interview_does()
    {
        var (host, session) = await StartAsync();
        using var _ = host;
        Scores(session, ("practical_application", 7m));
        var id = await CreateAsync(session);
        await using (var db = Factory.CreateDbContext())
        {
            await db.Interviews.IgnoreQueryFilters().Where(row => row.Id == id)
                .ExecuteUpdateAsync(rows => rows.SetProperty(row => row.Format, InterviewFormats.DesignRound), Ct);
        }

        Assert.Equal("completed", await CompleteAsync(session, id));

        Assert.Equal(70, Assert.Single(await EventsAsync()).Points);
    }

    [Fact]
    public async Task Two_answered_turns_earn_nothing()
    {
        var (host, session) = await StartAsync();
        using var _ = host;
        var id = await CreateAsync(session, answered: 2);
        await using (var db = Factory.CreateDbContext())
        {
            // A blank third answer is not an answer.
            var userId = await db.Interviews.IgnoreQueryFilters().Where(row => row.Id == id).Select(row => row.UserId).SingleAsync(Ct);
            await using var mine = Factory.CreateDbContextForUser(userId);
            var now = DateTimeOffset.UtcNow;
            mine.InterviewTurns.Add(new InterviewTurn
            {
                Id = Guid.NewGuid(),
                InterviewId = id,
                Sequence = 3,
                Question = "Question 3?",
                Answer = "  \n ",
                CompetencyKey = "dotnet.async-concurrency",
                QuestionType = "concept",
                CreatedAt = now,
                AnsweredAt = now,
            });
            await mine.SaveChangesAsync(Ct);
        }

        Assert.Equal("completed", await CompleteAsync(session, id));

        Assert.Empty(await EventsAsync());
        Assert.Equal(JsonValueKind.Null, (await ReportPointsAsync(session, id)).ValueKind);
    }

    [Fact]
    public async Task Three_answers_without_evaluations_earn()
    {
        var (host, session) = await StartAsync();
        using var _ = host;
        var id = await CreateAsync(session);

        await CompleteAsync(session, id);

        await using var db = Factory.CreateDbContext();
        Assert.Equal(0, await db.AnswerEvaluations.IgnoreQueryFilters().CountAsync(row => row.InterviewId == id, Ct));
        Assert.Equal(80, Assert.Single(await EventsAsync()).Points);
    }

    [Fact]
    public async Task Learning_mode_earns_nothing()
    {
        var (host, session) = await StartAsync();
        using var _ = host;
        var id = await CreateAsync(session, mode: InterviewModes.Learning);

        Assert.Equal("completed", await CompleteAsync(session, id));

        Assert.Empty(await EventsAsync());
    }

    [Fact]
    public async Task Failed_report_then_retry_earns_once()
    {
        var (host, session) = await StartAsync();
        using var _ = host;
        var id = await CreateAsync(session);
        session.Ai.FailByOperation[FakeAiProvider.Operations.Report] = new AiProviderException();

        Assert.Equal("failed", await CompleteAsync(session, id));
        Assert.Empty(await EventsAsync());
        Assert.Equal(JsonValueKind.Null, (await ReportPointsAsync(session, id)).ValueKind);
        session.Ai.FailByOperation.Remove(FakeAiProvider.Operations.Report);
        var retry = await PostAsync(session, id, "report/retry");

        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        AssertPoints((await ApiClient.ReadJson(retry)).GetProperty("signalPoints"), 80, true, "Silver");
        Assert.Single(await EventsAsync());
    }

    [Fact]
    public async Task Week_is_the_week_of_the_Interview_end()
    {
        var (host, session) = await StartAsync();
        using var _ = host;
        var id = await CreateAsync(session);
        // Sunday 2026-12-13 23:50 in Manila; the report completes in a later week.
        var endedAt = new DateTimeOffset(2026, 12, 13, 15, 50, 0, TimeSpan.Zero);
        await using (var db = Factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync(
                $"UPDATE interviews SET status = 'ended', ended_at = {endedAt} WHERE id = {id}", Ct);
        }

        Assert.Equal(HttpStatusCode.OK, (await PostAsync(session, id, "report/retry")).StatusCode);

        var row = Assert.Single(await EventsAsync());
        Assert.Equal(new DateOnly(2026, 12, 7), row.WeekStart);
        Assert.Equal(endedAt, row.EarnedAt);
    }

    [Fact]
    public async Task Fourth_higher_interview_drops_the_lowest()
    {
        var (host, session) = await StartAsync();
        using var _ = host;
        var ids = new List<Guid>();
        foreach (var score in new[] { 8m, 6m, 7m, 9m })
        {
            Scores(session, ("technical_accuracy", score));
            var id = await CreateAsync(session);
            await CompleteAsync(session, id);
            ids.Add(id);
        }

        AssertPoints(await ReportPointsAsync(session, ids[0]), 80, true, "Silver");
        AssertPoints(await ReportPointsAsync(session, ids[1]), 60, false);
        AssertPoints(await ReportPointsAsync(session, ids[2]), 70, true);
        AssertPoints(await ReportPointsAsync(session, ids[3]), 90, true);
    }

    [Fact]
    public async Task Event_write_failure_completes_report()
    {
        var (host, session) = await StartAsync();
        using var _ = host;
        var id = await CreateAsync(session);
        await using var db = Factory.CreateDbContext();
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE score_events ADD CONSTRAINT tmp_fail CHECK (false) NOT VALID", Ct);
        try
        {
            Assert.Equal("completed", await CompleteAsync(session, id));

            Assert.Empty(await EventsAsync());
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE score_events DROP CONSTRAINT tmp_fail", CancellationToken.None);
        }
    }

    [Fact]
    public async Task Deleting_the_Interview_removes_the_event()
    {
        var (host, session) = await StartAsync();
        using var _ = host;
        var id = await CreateAsync(session);
        await CompleteAsync(session, id);
        Assert.Single(await EventsAsync());

        var response = await ApiClient.SendAsync(
            session.Client, HttpMethod.Delete, $"/api/v1/interviews/{id}", session.Token, null);

        Assert.True(response.IsSuccessStatusCode);
        Assert.Empty(await EventsAsync());
    }
}
