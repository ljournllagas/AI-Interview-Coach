using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Interviews;

// A stale tracked entity must never overwrite a transition another request already committed (R6).
[Collection("api-interviews")]
public sealed class InterviewConcurrencyTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private static readonly InterviewPlanner Planner = new();

    [Fact]
    public async Task Abandon_after_a_concurrent_complete_keeps_the_interview_ended()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = IdOf(await CreateAsync(client, token));
        await SetStatusAsync(id, InterviewStatuses.Active);

        await using var db = Factory.CreateDbContext();
        await using var transaction = await db.Database.BeginTransactionAsync(Ct);
        await LockRowAsync(db, id);

        var abandon = PostAsync(client, token, id, "abandon");
        await WaitForBlockedRequestAsync();
        // The complete's conditional claim lands while the abandon holds a stale read of the row.
        await db.Database.ExecuteSqlAsync(
            $"UPDATE interviews SET status = 'ended', ended_at = now(), updated_at = now() WHERE id = {id}", Ct);
        await transaction.CommitAsync(Ct);

        var response = await abandon;
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(
            "This interview is already closed.",
            (await ApiClient.ReadJson(response)).GetProperty("detail").GetString());

        var row = await ReadInterviewAsync(id);
        Assert.Equal(InterviewStatuses.Ended, row.Status);
        Assert.Null(row.AbandonedAt);
        // The loser never releases the reservation the ended path reconciles.
        Assert.Equal("reserved", await ReservationStatusAsync(id));
    }

    [Fact]
    public async Task Start_racing_an_abandon_leaves_abandoned_with_no_turn()
    {
        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var ai = new FakeAiProvider
        {
            Respond = _ => Question("Opening question?"),
            BeforeOperation = async operation =>
            {
                if (operation == FakeAiProvider.Operations.Turn)
                {
                    entered.TrySetResult(true);
                    await release.Task;
                }
            },
        };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = IdOf(await CreateAsync(client, token));

        var start = PostAsync(client, token, id, "start");
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), Ct);
        var abandon = await PostAsync(client, token, id, "abandon");
        Assert.Equal(HttpStatusCode.OK, abandon.StatusCode);
        release.TrySetResult(true);

        var response = await start;

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Only a ready interview can start.", (await ApiClient.ReadJson(response))
            .GetProperty("detail").GetString());
        Assert.Equal(InterviewStatuses.Abandoned, (await ReadInterviewAsync(id)).Status);
        Assert.Equal(0, await CountTurnsAsync(id));
    }

    [Fact]
    public async Task A_sweep_does_not_overwrite_a_status_committed_while_it_held_the_row()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = IdOf(await CreateAsync(client, token));
        await SetStatusAsync(id, InterviewStatuses.Active, lastSeenSecondsAgo: 300);

        await using var db = Factory.CreateDbContext();
        await using var transaction = await db.Database.BeginTransactionAsync(Ct);
        await LockRowAsync(db, id);

        var read = client.GetAsync($"/api/v1/interviews/{id}", Ct);
        await WaitForBlockedRequestAsync();
        await db.Database.ExecuteSqlAsync(
            $"UPDATE interviews SET status = 'paused', updated_at = now() WHERE id = {id}", Ct);
        await transaction.CommitAsync(Ct);

        Assert.Equal(HttpStatusCode.OK, (await read).StatusCode);
        var row = await ReadInterviewAsync(id);
        Assert.Equal(InterviewStatuses.Paused, row.Status);
        Assert.Equal("reserved", await ReservationStatusAsync(id));
    }

    [Fact]
    public async Task No_turn_is_inserted_when_the_interview_ends_during_next_question_generation()
    {
        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var ai = new FakeAiProvider
        {
            Respond = _ => Question("Next question?"),
            BeforeOperation = async operation =>
            {
                if (operation == FakeAiProvider.Operations.Turn)
                {
                    entered.TrySetResult(true);
                    await release.Task;
                }
            },
        };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = IdOf(await CreateAsync(client, token));
        await SetStatusAsync(id, InterviewStatuses.Active);
        await SeedTurnAsync(id, 1, "First question?", await HighestWeightCompetencyAsync(id));

        var answer = AnswerAsync(client, token, id, Guid.NewGuid(), "An answer.");
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), Ct);

        await using var db = Factory.CreateDbContext();
        await using var transaction = await db.Database.BeginTransactionAsync(Ct);
        await LockRowAsync(db, id);
        await db.Database.ExecuteSqlAsync(
            $"UPDATE interviews SET status = 'ended', ended_at = now(), updated_at = now() WHERE id = {id}", Ct);
        release.TrySetResult(true);
        await WaitForBlockedRequestAsync();
        await transaction.CommitAsync(Ct);

        Assert.Equal(HttpStatusCode.OK, (await answer).StatusCode);
        Assert.Equal(1, await CountTurnsAsync(id));
        Assert.Equal(InterviewStatuses.Ended, (await ReadInterviewAsync(id)).Status);
    }

    private async Task LockRowAsync(AppDbContext db, Guid id) =>
        // Holds the row lock until this transaction ends, so the request's own write has to wait.
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM interviews WHERE id = {id} FOR UPDATE", Ct);

    // The request's write only starts waiting once it has already read the row.
    private async Task WaitForBlockedRequestAsync()
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(15);
        while (DateTimeOffset.UtcNow < deadline)
        {
            await using var db = Factory.CreateDbContext();
            var waiting = await db.Database
                .SqlQuery<int>(
                    $"SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE wait_event_type = 'Lock' AND datname = current_database()")
                .SingleAsync(Ct);
            if (waiting > 0)
            {
                return;
            }

            await Task.Delay(50, Ct);
        }

        throw new TimeoutException("No request blocked on the interview row.");
    }

    private async Task<JsonElement> CreateAsync(HttpClient client, string token) =>
        await ApiClient.ReadJson(
            await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/interviews", token, Body()));

    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string token,
        Guid id,
        string action) =>
        await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/{action}", token, null);

    private static Task<HttpResponseMessage> AnswerAsync(
        HttpClient client,
        string token,
        Guid id,
        Guid answerId,
        string? text) =>
        ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/interviews/{id}/answers",
            token,
            new { answerId, text });

    private async Task<string> HighestWeightCompetencyAsync(Guid id)
    {
        var row = await ReadInterviewAsync(id);
        return Planner.Parse(row.Plan).Competencies
            .OrderByDescending(competency => competency.Weight)
            .First()
            .Key;
    }

    private async Task<Interview> ReadInterviewAsync(Guid id)
    {
        await using var db = Factory.CreateDbContext();
        return await db.Interviews.AsNoTracking().SingleAsync(interview => interview.Id == id, Ct);
    }

    private async Task<int> CountTurnsAsync(Guid id)
    {
        await using var db = Factory.CreateDbContext();
        return await db.InterviewTurns.CountAsync(turn => turn.InterviewId == id, Ct);
    }

    private async Task<Guid> SeedTurnAsync(Guid interviewId, int sequence, string question, string competencyKey)
    {
        await using var db = Factory.CreateDbContext();
        var now = DateTimeOffset.UtcNow;
        var turn = new InterviewTurn
        {
            Id = Guid.NewGuid(),
            InterviewId = interviewId,
            Sequence = sequence,
            Question = question,
            CompetencyKey = competencyKey,
            QuestionType = "concept",
            CreatedAt = now,
        };
        db.InterviewTurns.Add(turn);
        await db.SaveChangesAsync(Ct);
        return turn.Id;
    }

    private async Task SetStatusAsync(Guid id, string status, int lastSeenSecondsAgo = 0)
    {
        var now = DateTimeOffset.UtcNow;
        await using var db = Factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"UPDATE interviews SET status = {status}, last_seen_at = {now.AddSeconds(-lastSeenSecondsAgo)}, last_checkpoint_at = {now} WHERE id = {id}",
            Ct);
    }

    private async Task<string> ReservationStatusAsync(Guid id)
    {
        await using var db = Factory.CreateDbContext();
        return await db.AiUsageLedger.AsNoTracking()
            .Where(entry => entry.OperationId == $"interview:{id}:reservation")
            .Select(entry => entry.ReservationStatus)
            .SingleAsync(Ct);
    }

    private static Guid IdOf(JsonElement created) =>
        created.GetProperty("interview").GetProperty("id").GetGuid();

    private static TurnModel Question(string question) => new(question, false, "concept");

    private static object Body() => new
    {
        careerProfileKey = "dotnet-backend-engineer",
        // Junior plans have no behavioral round, so the provider writes the opening question.
        targetLevel = "junior",
        mode = "interview",
        channel = "text",
    };
}
