using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Interviews;

[Collection("api-interviews")]
public sealed class InterviewLifecycleTests(ApiFactory factory) : InterviewTestBase(factory)
{
    [Fact]
    public async Task Pause_adds_the_gap_releases_the_reservation_and_clears_the_reason()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = IdOf(await CreateAsync(client, token));
        await SetStatusAsync(id, InterviewStatuses.Active, lastSeenSecondsAgo: 30, activeSeconds: 10);
        await ExecuteAsync($"UPDATE interviews SET paused_reason = 'budget' WHERE id = {id}");

        var response = await PostAsync(client, token, id, "pause");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var interview = (await ApiClient.ReadJson(response)).GetProperty("interview");
        Assert.Equal(InterviewStatuses.Paused, interview.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, interview.GetProperty("pausedReason").ValueKind);
        Assert.Equal(40, interview.GetProperty("activeSeconds").GetInt32());
        Assert.Equal(0m, interview.GetProperty("reservationPhp").GetDecimal());
        Assert.Equal(40, (await ReadInterviewAsync(id)).ActiveSeconds);
        Assert.Equal("released", await ReservationStatusAsync(id));
    }

    [Fact]
    public async Task Resume_after_a_stale_active_interview_first_becomes_interrupted()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = IdOf(await CreateAsync(client, token));
        await SetStatusAsync(id, InterviewStatuses.Active, lastSeenSecondsAgo: 300);

        var response = await PostAsync(client, token, id, "resume");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var interview = (await ApiClient.ReadJson(response)).GetProperty("interview");
        Assert.Equal(InterviewStatuses.Active, interview.GetProperty("status").GetString());
        Assert.Equal(1.25m, interview.GetProperty("reservationPhp").GetDecimal());
        Assert.Equal("reserved", await ReservationStatusAsync(id));
    }

    [Fact]
    public async Task Resume_after_a_long_pause_is_not_immediately_interrupted()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = IdOf(await CreateAsync(client, token));
        await SetStatusAsync(id, InterviewStatuses.Paused, lastSeenSecondsAgo: 300);

        var response = await PostAsync(client, token, id, "resume");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var detail = await ReadAsync(client, id);
        Assert.Equal(InterviewStatuses.Active, detail.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Resume_past_the_window_returns_RESUME_EXPIRED_and_leaves_the_row_expired()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = IdOf(await CreateAsync(client, token));
        await SetStatusAsync(id, InterviewStatuses.Paused, checkpointDaysAgo: 8);

        var response = await PostAsync(client, token, id, "resume");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("INTERVIEW_RESUME_EXPIRED", body.GetProperty("code").GetString());
        Assert.Equal("This interview can no longer be resumed.", body.GetProperty("detail").GetString());

        var detail = await ReadAsync(client, id);
        Assert.Equal(InterviewStatuses.Expired, detail.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.String, detail.GetProperty("expiredAt").ValueKind);
        Assert.Equal("released", await ReservationStatusAsync(id));
    }

    [Fact]
    public async Task Resume_of_an_already_expired_interview_is_INVALID_STATE()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = IdOf(await CreateAsync(client, token));
        await SetStatusAsync(id, InterviewStatuses.Expired);
        await ReleaseReservationAsync(id);

        var response = await PostAsync(client, token, id, "resume");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("INTERVIEW_INVALID_STATE", body.GetProperty("code").GetString());
        Assert.Equal("Only a paused or interrupted interview can resume.", body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Resume_that_does_not_fit_the_budget_stays_paused()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = IdOf(await CreateAsync(client, token));
        await SetStatusAsync(id, InterviewStatuses.Paused);
        await ReleaseReservationAsync(id);
        await using (var db = Factory.CreateDbContext())
        {
            await InsertLedgerRowAsync(db, Guid.NewGuid(), "at-cap", 1000m, DateTimeOffset.UtcNow);
        }

        var response = await PostAsync(client, token, id, "resume");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("AI_BUDGET_LIMIT_REACHED", body.GetProperty("code").GetString());
        Assert.Equal(
            "The monthly AI budget doesn't have room for this interview.",
            body.GetProperty("detail").GetString());
        Assert.Equal(InterviewStatuses.Paused, (await ReadAsync(client, id)).GetProperty("status").GetString());
        Assert.Equal("released", await ReservationStatusAsync(id));
    }

    [Fact]
    public async Task A_stale_active_interview_is_swept_on_read_and_list()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = IdOf(await CreateAsync(client, token));
        await SetStatusAsync(id, InterviewStatuses.Active, lastSeenSecondsAgo: 300);

        var detail = await ReadAsync(client, id);
        var list = await ApiClient.ReadJson(
            await client.GetAsync("/api/v1/interviews", Ct));

        Assert.Equal(InterviewStatuses.Interrupted, detail.GetProperty("status").GetString());
        Assert.Equal(
            InterviewStatuses.Interrupted,
            list.EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == id)
                .GetProperty("status").GetString());
        Assert.Equal("released", await ReservationStatusAsync(id));
    }

    [Fact]
    public async Task Create_sweeps_a_stale_active_interview_to_interrupted_then_expired()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var staleId = IdOf(await CreateAsync(client, token));
        await SetStatusAsync(
            staleId, InterviewStatuses.Active, lastSeenSecondsAgo: 300, checkpointDaysAgo: 8);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/interviews", token, Body());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(InterviewStatuses.Expired, (await ReadInterviewAsync(staleId)).Status);
        Assert.Equal(2, await CountAsync());
    }

    [Theory]
    [InlineData(InterviewStatuses.Paused)]
    [InlineData(InterviewStatuses.Interrupted)]
    public async Task Complete_from_paused_or_interrupted_keeps_the_reservation_released(string status)
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = IdOf(await CreateAsync(client, token));
        await SetStatusAsync(id, status);
        await ReleaseReservationAsync(id);
        await AddTurnSpendAsync(id, 2m);

        var response = await PostAsync(client, token, id, "complete");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal(InterviewStatuses.Ended, body.GetProperty("interview").GetProperty("status").GetString());
        Assert.True(body.GetProperty("ended").GetBoolean());
        Assert.Equal("released", await ReservationStatusAsync(id));
        Assert.Equal(2m, await ReservationActualAsync(id));
    }

    [Fact]
    public async Task Complete_from_expired_stamps_the_actual_spend()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = IdOf(await CreateAsync(client, token));
        await SetStatusAsync(id, InterviewStatuses.Expired);
        await ReleaseReservationAsync(id);
        await AddTurnSpendAsync(id, 3m);

        var response = await PostAsync(client, token, id, "complete");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("released", await ReservationStatusAsync(id));
        Assert.Equal(3m, await ReservationActualAsync(id));
    }

    [Fact]
    public async Task Abandon_releases_the_reservation_and_stamps_the_time()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = IdOf(await CreateAsync(client, token));
        await SetStatusAsync(id, InterviewStatuses.Active);

        var response = await PostAsync(client, token, id, "abandon");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        var interview = body.GetProperty("interview");
        Assert.Equal(InterviewStatuses.Abandoned, interview.GetProperty("status").GetString());
        Assert.True(body.GetProperty("ended").GetBoolean());
        Assert.Equal(JsonValueKind.String, interview.GetProperty("abandonedAt").ValueKind);
        Assert.Equal("released", await ReservationStatusAsync(id));
    }

    [Fact]
    public async Task Each_action_returns_its_specific_409_detail()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = IdOf(await CreateAsync(client, token));

        Assert.Equal("Only an active interview can pause.", await DetailAsync(client, token, id, "pause"));
        Assert.Equal(
            "Only a paused or interrupted interview can resume.",
            await DetailAsync(client, token, id, "resume"));
        Assert.Equal(
            "Only an active interview can heartbeat.",
            await DetailAsync(client, token, id, "heartbeat"));

        Assert.Equal(HttpStatusCode.OK, (await PostAsync(client, token, id, "complete")).StatusCode);
        var again = await PostAsync(client, token, id, "complete");
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal("failed", (await ApiClient.ReadJson(again)).GetProperty("reportStatus").GetString());
        Assert.Equal("This interview is already closed.", await DetailAsync(client, token, id, "abandon"));
    }

    [Fact]
    public async Task Heartbeat_returns_204_and_advances_the_checkpoint()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = IdOf(await CreateAsync(client, token));
        await SetStatusAsync(id, InterviewStatuses.Active, lastSeenSecondsAgo: 30, activeSeconds: 10);
        var before = (await ReadInterviewAsync(id)).LastCheckpointAt;

        var response = await PostAsync(client, token, id, "heartbeat");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var row = await ReadInterviewAsync(id);
        Assert.Equal(40, row.ActiveSeconds);
        Assert.True(row.LastCheckpointAt > before);
        Assert.Equal(InterviewStatuses.Active, row.Status);
    }

    [Fact]
    public async Task Heartbeat_ends_the_interview_at_the_duration_limit()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = IdOf(await CreateAsync(client, token));
        await SetStatusAsync(id, InterviewStatuses.Active, lastSeenSecondsAgo: 1, activeSeconds: 1799);

        var response = await PostAsync(client, token, id, "heartbeat");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.True(body.GetProperty("ended").GetBoolean());
        Assert.Equal(InterviewStatuses.Ended, body.GetProperty("interview").GetProperty("status").GetString());
        var row = await ReadInterviewAsync(id);
        Assert.Equal(1800, row.ActiveSeconds);
        Assert.NotNull(row.EndedAt);
        Assert.Equal("reconciled", await ReservationStatusAsync(id));
    }

    [Fact]
    public async Task Complete_adds_the_final_gap_only_from_active()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var activeId = IdOf(await CreateAsync(client, token));
        await SetStatusAsync(activeId, InterviewStatuses.Active, lastSeenSecondsAgo: 30, activeSeconds: 60);
        await PostAsync(client, token, activeId, "complete");
        Assert.Equal(90, (await ReadInterviewAsync(activeId)).ActiveSeconds);

        var pausedId = IdOf(await CreateAsync(client, token));
        await SetStatusAsync(pausedId, InterviewStatuses.Paused, lastSeenSecondsAgo: 30, activeSeconds: 60);
        await PostAsync(client, token, pausedId, "complete");
        Assert.Equal(60, (await ReadInterviewAsync(pausedId)).ActiveSeconds);
    }

    [Fact]
    public async Task Resume_does_not_immediately_pause_for_lifetime_spend()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = IdOf(await CreateAsync(client, token));
        await SetStatusAsync(id, InterviewStatuses.Active);
        await AddTurnSpendAsync(id, 5m);
        await PostAsync(client, token, id, "pause");

        var response = await PostAsync(client, token, id, "resume");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var interview = (await ApiClient.ReadJson(response)).GetProperty("interview");
        Assert.Equal(InterviewStatuses.Active, interview.GetProperty("status").GetString());
        Assert.Equal(1.25m, interview.GetProperty("reservationPhp").GetDecimal());
        var row = await ReadInterviewAsync(id);
        Assert.Equal(5m, row.ReservationSpendBaselinePhp);
        Assert.Equal("reserved", await ReservationStatusAsync(id));
    }

    [Fact]
    public async Task Signed_out_requests_are_401_and_mutations_need_the_csrf_token()
    {
        using var host = Factory.WithConfig();
        using (var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
        }))
        {
            Assert.Equal(
                HttpStatusCode.Unauthorized,
                (await anonymous.GetAsync("/api/v1/interviews", Ct)).StatusCode);
        }

        var (client, _) = await ApiClient.SignedInAsync(host);
        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/interviews", null, Body());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string token,
        Guid id,
        string action) =>
        await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/{action}", token, null);

    private async Task<string> DetailAsync(HttpClient client, string token, Guid id, string action)
    {
        var response = await PostAsync(client, token, id, action);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("INTERVIEW_INVALID_STATE", body.GetProperty("code").GetString());
        return body.GetProperty("detail").GetString()!;
    }

    private async Task<JsonElement> CreateAsync(HttpClient client, string token) =>
        await ApiClient.ReadJson(
            await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/interviews", token, Body()));

    private async Task<JsonElement> ReadAsync(HttpClient client, Guid id) =>
        await ApiClient.ReadJson(await client.GetAsync($"/api/v1/interviews/{id}", Ct));

    private async Task<Interview> ReadInterviewAsync(Guid id)
    {
        await using var db = Factory.CreateDbContext();
        return await db.Interviews.AsNoTracking().SingleAsync(interview => interview.Id == id, Ct);
    }

    private async Task<int> CountAsync()
    {
        await using var db = Factory.CreateDbContext();
        return await db.Interviews.CountAsync(Ct);
    }

    private async Task SetStatusAsync(
        Guid id,
        string status,
        int lastSeenSecondsAgo = 0,
        int activeSeconds = 0,
        int? checkpointDaysAgo = null)
    {
        var now = DateTimeOffset.UtcNow;
        var lastSeen = now.AddSeconds(-lastSeenSecondsAgo);
        var checkpoint = checkpointDaysAgo is null ? now : now.AddDays(-checkpointDaysAgo.Value);
        await ExecuteAsync(
            $"UPDATE interviews SET status = {status}, active_seconds = {activeSeconds}, last_seen_at = {lastSeen}, last_checkpoint_at = {checkpoint} WHERE id = {id}");
    }

    private async Task ReleaseReservationAsync(Guid id) =>
        await ExecuteAsync(
            $"UPDATE ai_usage_ledger SET reservation_status = 'released', actual_cost_php = 0, reconciled_at = now() WHERE id = (SELECT reservation_ledger_entry_id FROM interviews WHERE id = {id})");

    private async Task AddTurnSpendAsync(Guid id, decimal php)
    {
        await using var db = Factory.CreateDbContext();
        await InsertLedgerRowAsync(
            db,
            Guid.NewGuid(),
            $"interview:{id}:turn:1:gen:abcdef01",
            php,
            DateTimeOffset.UtcNow);
    }

    private async Task<string> ReservationStatusAsync(Guid id)
    {
        await using var db = Factory.CreateDbContext();
        return await db.AiUsageLedger.AsNoTracking()
            .Where(entry => entry.OperationId == $"interview:{id}:reservation")
            .Select(entry => entry.ReservationStatus)
            .SingleAsync(Ct);
    }

    private async Task<decimal?> ReservationActualAsync(Guid id)
    {
        await using var db = Factory.CreateDbContext();
        return await db.AiUsageLedger.AsNoTracking()
            .Where(entry => entry.OperationId == $"interview:{id}:reservation")
            .Select(entry => entry.ActualCostPhp)
            .SingleAsync(Ct);
    }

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
