using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Leaderboards;
using InterviewCoach.Domain.Leaderboards;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Leaderboards;

[Collection("api")]
public sealed class RivalCompletionTests(ApiFactory factory) : LeaderboardTestData(factory)
{
    private const string Challenge = "keyset-page-filter";

    private sealed class PassingRunner : ICodeExecutionRunner
    {
        public Task<CodeExecutionResult> RunAsync(CodeExecutionRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(new CodeExecutionResult(CodeExecutionStatus.Passed, 4, 4, [], null, null, false));
    }

    [Fact]
    public async Task Passing_completes_the_challenge_and_gives_both_users_5_points()
    {
        using var host = Factory.WithCodingRunner(new PassingRunner());
        var sender = await MemberAsync(host, "Sender", passed: true);
        var receiver = await MemberAsync(host, "Receiver");
        var id = await ChallengeAsync(sender, receiver);

        await SubmitAsync(receiver);

        var row = await RowAsync(id);
        Assert.Equal("completed", row.Status);
        var pass = Assert.Single(await EventsAsync(receiver.UserId, ScoreSources.CodingPass));
        Assert.Equal(pass.EarnedAt, row.ResolvedAt);
        foreach (var user in new[] { sender, receiver })
        {
            var bonus = Assert.Single(await EventsAsync(user.UserId, ScoreSources.RivalBonus));
            Assert.Equal((5, id.ToString(), Backend), (bonus.Points, bonus.SourceKey, bonus.CareerProfileKey));
            Assert.Equal((pass.EarnedAt, pass.WeekStart), (bonus.EarnedAt, bonus.WeekStart));
        }
    }

    [Fact]
    public async Task Two_senders_of_one_challenge_both_complete()
    {
        using var host = Factory.WithCodingRunner(new PassingRunner());
        var first = await MemberAsync(host, "First", passed: true);
        var second = await MemberAsync(host, "Second", passed: true);
        var receiver = await MemberAsync(host, "Receiver");
        var ids = new[] { await ChallengeAsync(first, receiver), await ChallengeAsync(second, receiver) };

        await SubmitAsync(receiver);

        foreach (var id in ids)
        {
            Assert.Equal("completed", (await RowAsync(id)).Status);
        }

        Assert.Equal(2, (await EventsAsync(receiver.UserId, ScoreSources.RivalBonus)).Count);
        Assert.Single(await EventsAsync(first.UserId, ScoreSources.RivalBonus));
        Assert.Single(await EventsAsync(second.UserId, ScoreSources.RivalBonus));
    }

    [Theory]
    [InlineData("opened")]
    [InlineData("passed")]
    public async Task Receiver_who_opened_or_passed_cannot_complete(string before)
    {
        using var host = Factory.WithCodingRunner(new PassingRunner());
        var sender = await MemberAsync(host, "Sender", passed: true);
        var receiver = await MemberAsync(host, "Receiver", passed: before == "passed");
        if (before == "opened")
        {
            await using var db = Factory.CreateDbContextForUser(receiver.UserId);
            db.CodingSolutionOpens.Add(new CodingSolutionOpen
            {
                UserId = receiver.UserId,
                CareerProfileKey = Backend,
                ChallengeKey = Challenge,
                FirstViewedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync(Ct);
        }

        var id = await ChallengeAsync(sender, receiver);

        await SubmitAsync(receiver);

        await AssertNotCompletedAsync(id, "open");
    }

    [Theory]
    [InlineData("declined")]
    [InlineData("expired")]
    public async Task Declined_or_expired_challenge_does_not_complete(string end)
    {
        using var host = Factory.WithCodingRunner(new PassingRunner());
        var sender = await MemberAsync(host, "Sender", passed: true);
        var receiver = await MemberAsync(host, "Receiver");
        var id = await ChallengeAsync(sender, receiver);
        if (end == "declined")
        {
            Assert.Equal(
                HttpStatusCode.NoContent,
                (await SendAsync(receiver, HttpMethod.Post, $"/api/v1/rival-challenges/{id}/decline")).StatusCode);
        }
        else
        {
            await using var db = Factory.CreateDbContext();
            await db.RivalChallenges.IgnoreQueryFilters().Where(row => row.Id == id).ExecuteUpdateAsync(set => set
                .SetProperty(row => row.CreatedAt, DateTimeOffset.UtcNow.AddDays(-8))
                .SetProperty(row => row.ExpiresAt, DateTimeOffset.UtcNow.AddDays(-1)), Ct);
        }

        await SubmitAsync(receiver);

        // An expired row keeps "open" in the database and reads as expired.
        await AssertNotCompletedAsync(id, end == "declined" ? "declined" : "open");
    }

    [Fact]
    public async Task A_second_passing_attempt_adds_no_bonus()
    {
        using var host = Factory.WithCodingRunner(new PassingRunner());
        var sender = await MemberAsync(host, "Sender", passed: true);
        var late = await MemberAsync(host, "Late", passed: true);
        var receiver = await MemberAsync(host, "Receiver");
        await ChallengeAsync(sender, receiver);
        await SubmitAsync(receiver);
        var lateId = await ChallengeAsync(late, receiver);

        await SubmitAsync(receiver);

        Assert.Equal("open", (await RowAsync(lateId)).Status);
        Assert.Single(await EventsAsync(receiver.UserId, ScoreSources.RivalBonus));
        Assert.Single(await EventsAsync(sender.UserId, ScoreSources.RivalBonus));
        Assert.Empty(await EventsAsync(late.UserId, ScoreSources.RivalBonus));
    }

    [Fact]
    public async Task Sender_points_show_on_the_board_and_in_score_events()
    {
        using var host = Factory.WithCodingRunner(new PassingRunner());
        var sender = await MemberAsync(host, "Sender", passed: true);
        var receiver = await MemberAsync(host, "Receiver");
        await ChallengeAsync(sender, receiver);

        await SubmitAsync(receiver);

        var board = await GetAsync(sender, $"/api/v1/leaderboards/{Backend}");
        Assert.Equal(15, board.GetProperty("viewer").GetProperty("row").GetProperty("points").GetInt32());
        var item = Assert.Single(
            (await GetAsync(sender, "/api/v1/leaderboard/me/score-events")).GetProperty("items").EnumerateArray(),
            entry => entry.GetProperty("source").GetString() == "rival_bonus");
        Assert.Equal(5, item.GetProperty("points").GetInt32());
        Assert.True(item.GetProperty("counted").GetBoolean());
    }

    [Fact]
    public async Task Failed_bonus_write_keeps_the_attempt_and_the_coding_pass_event()
    {
        using var host = Factory.WithCodingRunner(new PassingRunner());
        var sender = await MemberAsync(host, "Sender", passed: true);
        var receiver = await MemberAsync(host, "Receiver");
        var id = await ChallengeAsync(sender, receiver);
        await using var db = Factory.CreateDbContext();
        await db.Database.ExecuteSqlRawAsync(
            """
            CREATE FUNCTION test_fail_rival_bonus() RETURNS trigger AS $$
            BEGIN
              IF NEW.source = 'rival_bonus' THEN RAISE EXCEPTION 'test'; END IF;
              RETURN NEW;
            END $$ LANGUAGE plpgsql;
            CREATE TRIGGER test_fail_rival_bonus BEFORE INSERT ON score_events
              FOR EACH ROW EXECUTE FUNCTION test_fail_rival_bonus();
            """, Ct);
        try
        {
            await SubmitAsync(receiver);
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync(
                "DROP TRIGGER test_fail_rival_bonus ON score_events; DROP FUNCTION test_fail_rival_bonus();", Ct);
        }

        Assert.Single(await EventsAsync(receiver.UserId, ScoreSources.CodingPass));
        Assert.Equal(
            1, await db.CodingAttempts.IgnoreQueryFilters().CountAsync(row => row.UserId == receiver.UserId, Ct));
        await AssertNotCompletedAsync(id, "open");
    }

    [Fact]
    public async Task Sender_deletion_during_a_completion_does_not_deadlock()
    {
        using var host = Factory.WithCodingRunner(new PassingRunner());
        var sender = await MemberAsync(host, "Sender", passed: true);
        var receiver = await MemberAsync(host, "Receiver");
        await ChallengeAsync(sender, receiver);
        await using var holder = Factory.CreateDbContext();
        await using var hold = await holder.Database.BeginTransactionAsync(Ct);
        // An account deletion of the sender locks the user row, then the cascade removes the challenge.
        await holder.Database.ExecuteSqlAsync($"SELECT 1 FROM users WHERE id = {sender.UserId} FOR UPDATE", Ct);
        var submission = SubmitAsync(receiver);
        await WaitForBlockedAsync(1);
        // Longer than PostgreSQL's deadlock check of the submission, so that a cycle fails this side.
        await Task.Delay(TimeSpan.FromSeconds(1.5), Ct);

        await holder.Database.ExecuteSqlAsync($"DELETE FROM users WHERE id = {sender.UserId}", Ct);
        await hold.CommitAsync(Ct);

        await submission;
        Assert.Single(await EventsAsync(receiver.UserId, ScoreSources.CodingPass));
        Assert.Empty(await EventsAsync(receiver.UserId, ScoreSources.RivalBonus));
    }

    /// <summary>A signed-in member on the host with the coding runner.</summary>
    private async Task<Viewer> MemberAsync(WebApplicationFactory<Program> host, string name, bool passed = false)
    {
        var email = $"viewer-{Guid.NewGuid():N}@example.test";
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        await using var db = Factory.CreateDbContext();
        var userId = (await db.Users.SingleAsync(row => row.Email == email, Ct)).Id;
        var viewer = new Viewer(client, token, userId, Guid.NewGuid(), name, email);
        await JoinAsync(new Seeded(userId, viewer.MemberId, name, email));
        if (passed)
        {
            await SeedPassAsync(userId, Challenge);
        }

        return viewer;
    }

    private async Task<Guid> ChallengeAsync(Viewer sender, Viewer receiver)
    {
        var response = await SendAsync(
            sender, HttpMethod.Post, "/api/v1/rival-challenges",
            new { memberId = receiver.MemberId, profileKey = Backend, challengeKey = Challenge });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await using var db = Factory.CreateDbContext();
        return (await db.RivalChallenges.IgnoreQueryFilters()
            .SingleAsync(row => row.UserId == sender.UserId && row.ReceiverUserId == receiver.UserId, Ct)).Id;
    }

    private static async Task SubmitAsync(Viewer viewer) =>
        Assert.Equal(
            HttpStatusCode.Created,
            (await SendAsync(
                viewer, HttpMethod.Post, "/api/v1/coding-attempts", new { challengeKey = Challenge, code = "x = 1" }))
            .StatusCode);

    private async Task<RivalChallenge> RowAsync(Guid id)
    {
        await using var db = Factory.CreateDbContext();
        return await db.RivalChallenges.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.Id == id, Ct);
    }

    private async Task<List<ScoreEvent>> EventsAsync(Guid userId, string source)
    {
        await using var db = Factory.CreateDbContext();
        return await db.ScoreEvents.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.UserId == userId && row.Source == source)
            .ToListAsync(Ct);
    }

    private async Task AssertNotCompletedAsync(Guid id, string status)
    {
        Assert.Equal(status, (await RowAsync(id)).Status);
        await using var db = Factory.CreateDbContext();
        Assert.False(await db.ScoreEvents.IgnoreQueryFilters()
            .AnyAsync(row => row.Source == ScoreSources.RivalBonus, Ct));
    }
}
