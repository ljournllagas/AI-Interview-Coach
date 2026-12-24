using System.Net;
using InterviewCoach.Application.Leaderboards;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.Leaderboards;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Leaderboards;

[Collection("api")]
public sealed class KudosTests(ApiFactory factory) : LeaderboardTestData(factory)
{
    [Fact]
    public async Task Send_twice_stores_one_row_for_this_week()
    {
        var sender = await SignInMemberAsync();
        var receiver = await SeedMemberAsync("Ada");

        await AssertNoContentAsync(sender, HttpMethod.Post, receiver.MemberId);
        await AssertNoContentAsync(sender, HttpMethod.Post, receiver.MemberId);

        var row = Assert.Single(await RowsAsync());
        Assert.Equal(
            (sender.UserId, receiver.UserId, Backend, LeaderboardRules.WeekStart(DateTimeOffset.UtcNow)),
            (row.UserId, row.ReceiverUserId, row.CareerProfileKey, row.WeekStart));
    }

    [Fact]
    public async Task Another_profile_and_another_week_each_take_their_own_kudos()
    {
        var sender = await SignInMemberAsync(selected: [Backend, Ai]);
        var receiver = await SeedMemberAsync("Ada", selected: [Backend, Ai]);
        var thisWeek = LeaderboardRules.WeekStart(DateTimeOffset.UtcNow);
        var lastWeek = thisWeek.AddDays(-7);
        await using (var db = Factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO leaderboard_kudos (giver_user_id, receiver_user_id, career_profile_key, week_start, created_at)
                VALUES ({sender.UserId}, {receiver.UserId}, {Backend}, {lastWeek}, now() - interval '7 days')
                """, Ct);
        }

        await AssertNoContentAsync(sender, HttpMethod.Post, receiver.MemberId);
        await AssertNoContentAsync(sender, HttpMethod.Post, receiver.MemberId, Ai);

        Assert.Equal(3, (await RowsAsync()).Count);

        await AssertNoContentAsync(sender, HttpMethod.Delete, receiver.MemberId);

        Assert.Equal(
            [(Ai, thisWeek), (Backend, lastWeek)],
            (await RowsAsync()).Select(row => (row.CareerProfileKey, row.WeekStart)).Order());
    }

    [Fact]
    public async Task Kudos_earn_no_points()
    {
        var sender = await SignInMemberAsync();
        var receiver = await SeedMemberAsync("Ada");

        await AssertNoContentAsync(sender, HttpMethod.Post, receiver.MemberId);

        await using var db = Factory.CreateDbContext();
        Assert.False(await db.ScoreEvents.IgnoreQueryFilters()
            .AnyAsync(row => row.UserId == sender.UserId || row.UserId == receiver.UserId, Ct));
    }

    [Theory]
    [InlineData("hidden")]
    [InlineData("switched_off")]
    [InlineData("not_selected")]
    [InlineData("no_member_row")]
    public async Task Sender_not_visible_on_the_profile_gets_409(string cause)
    {
        var sender = cause switch
        {
            "hidden" => await SignInMemberAsync(visible: false),
            "switched_off" => await SignInMemberAsync(hiddenProfile: Backend),
            "not_selected" => await SignInMemberAsync(selected: [Ai]),
            _ => await SignInAsync(),
        };
        var receiver = await SeedMemberAsync("Ada");

        await AssertProblemAsync(
            await SendAsync(sender, HttpMethod.Post, Path(receiver.MemberId)),
            HttpStatusCode.Conflict, "SENDER_NOT_VISIBLE");

        Assert.Empty(await RowsAsync());
    }

    [Fact]
    public async Task Receiver_hidden_on_the_profile_gets_404_there_and_not_on_another()
    {
        var sender = await SignInMemberAsync(selected: [Backend, Ai]);
        var receiver = await SeedMemberAsync("Ada", selected: [Backend, Ai], hiddenProfile: Backend);

        await AssertProblemAsync(
            await SendAsync(sender, HttpMethod.Post, Path(receiver.MemberId)),
            HttpStatusCode.NotFound, "MEMBER_NOT_FOUND");
        await AssertNoContentAsync(sender, HttpMethod.Post, receiver.MemberId, Ai);

        Assert.Equal(Ai, Assert.Single(await RowsAsync()).CareerProfileKey);
    }

    [Fact]
    public async Task Unknown_member_returns_404_and_own_member_returns_400()
    {
        var sender = await SignInMemberAsync();

        await AssertProblemAsync(
            await SendAsync(sender, HttpMethod.Post, Path(Guid.NewGuid())),
            HttpStatusCode.NotFound, "MEMBER_NOT_FOUND");
        await AssertProblemAsync(
            await SendAsync(sender, HttpMethod.Post, Path(sender.MemberId)),
            HttpStatusCode.BadRequest, "CANNOT_TARGET_SELF");
    }

    [Fact]
    public async Task Blocked_pair_gets_404_in_both_directions()
    {
        var one = await SignInMemberAsync();
        var two = await SignInMemberAsync(name: "Other");
        var block = await SendAsync(one, HttpMethod.Put, $"/api/v1/leaderboard-members/{two.MemberId}/block");
        Assert.Equal(HttpStatusCode.NoContent, block.StatusCode);

        await AssertProblemAsync(
            await SendAsync(one, HttpMethod.Post, Path(two.MemberId)), HttpStatusCode.NotFound, "MEMBER_NOT_FOUND");
        await AssertProblemAsync(
            await SendAsync(two, HttpMethod.Post, Path(one.MemberId)), HttpStatusCode.NotFound, "MEMBER_NOT_FOUND");
    }

    [Fact]
    public async Task The_31st_kudos_of_a_Manila_day_returns_429()
    {
        var sender = await SignInMemberAsync();
        var first = await SeedMemberAsync("Ada");
        var second = await SeedMemberAsync("Grace");
        await AssertNoContentAsync(sender, HttpMethod.Post, first.MemberId);
        await SeedSentAsync(sender.UserId, 29);

        await AssertProblemAsync(
            await SendAsync(sender, HttpMethod.Post, Path(second.MemberId)),
            HttpStatusCode.TooManyRequests, "KUDOS_LIMIT");
        // A repeat of a sent kudos is not a new one.
        await AssertNoContentAsync(sender, HttpMethod.Post, first.MemberId);
        // Take back frees one of the 30.
        await AssertNoContentAsync(sender, HttpMethod.Delete, first.MemberId);
        await AssertNoContentAsync(sender, HttpMethod.Post, second.MemberId);

        // A row from Manila midnight counts. A row from before it does not.
        var midnight = new DateTimeOffset(
            DateTimeOffset.UtcNow.ToOffset(ProgressActivityRules.ManilaOffset).Date,
            ProgressActivityRules.ManilaOffset).ToUniversalTime();
        await using var db = Factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"UPDATE leaderboard_kudos SET created_at = {midnight} WHERE giver_user_id = {sender.UserId}", Ct);
        await AssertProblemAsync(
            await SendAsync(sender, HttpMethod.Post, Path(first.MemberId)),
            HttpStatusCode.TooManyRequests, "KUDOS_LIMIT");
        await db.Database.ExecuteSqlAsync(
            $"UPDATE leaderboard_kudos SET created_at = {midnight.AddSeconds(-1)} WHERE receiver_user_id = {second.UserId}",
            Ct);

        await AssertNoContentAsync(sender, HttpMethod.Post, first.MemberId);
    }

    [Fact]
    public async Task Take_back_removes_only_the_own_row_and_returns_204_twice()
    {
        var one = await SignInMemberAsync();
        var two = await SignInMemberAsync(name: "Other");
        var receiver = await SeedMemberAsync("Ada");
        await AssertNoContentAsync(one, HttpMethod.Post, receiver.MemberId);
        await AssertNoContentAsync(two, HttpMethod.Post, receiver.MemberId);
        await using (var db = Factory.CreateDbContext())
        {
            // A row of last week is not "this week".
            var lastWeek = LeaderboardRules.WeekStart(DateTimeOffset.UtcNow).AddDays(-7);
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO leaderboard_kudos (giver_user_id, receiver_user_id, career_profile_key, week_start, created_at)
                VALUES ({one.UserId}, {receiver.UserId}, {Backend}, {lastWeek}, now())
                """, Ct);
        }

        await AssertNoContentAsync(one, HttpMethod.Delete, receiver.MemberId);
        await AssertNoContentAsync(one, HttpMethod.Delete, receiver.MemberId);
        await AssertNoContentAsync(one, HttpMethod.Delete, Guid.NewGuid());

        var left = await RowsAsync();
        Assert.Equal(2, left.Count);
        Assert.Contains(left, row => row.UserId == two.UserId);
        Assert.Contains(left, row => row.UserId == one.UserId
            && row.WeekStart < LeaderboardRules.WeekStart(DateTimeOffset.UtcNow));
    }

    [Theory]
    [InlineData("")]
    [InlineData("?profile=")]
    [InlineData("?profile=dotnet-backend-engineer&profile=ai-engineer")]
    [InlineData("?profile=dotnet-backend-engineer&week=1")]
    public async Task Query_that_is_not_one_profile_returns_400(string query)
    {
        var sender = await SignInMemberAsync();
        var receiver = await SeedMemberAsync("Ada");

        foreach (var method in new[] { HttpMethod.Post, HttpMethod.Delete })
        {
            await AssertProblemAsync(
                await SendAsync(sender, method, $"/api/v1/leaderboard-members/{receiver.MemberId}/kudos{query}"),
                HttpStatusCode.BadRequest, "INVALID_QUERY");
        }

        Assert.Empty(await RowsAsync());
    }

    [Fact]
    public async Task Write_without_antiforgery_token_returns_400()
    {
        var sender = await SignInMemberAsync();
        var receiver = await SeedMemberAsync("Ada");
        await AssertNoContentAsync(sender, HttpMethod.Post, receiver.MemberId);

        foreach (var method in new[] { HttpMethod.Post, HttpMethod.Delete })
        {
            var response = await ApiClient.SendAsync(
                sender.Client, method, Path(receiver.MemberId), token: null, body: null);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        Assert.Single(await RowsAsync());
    }

    private static string Path(Guid memberId, string profile = Backend) =>
        $"/api/v1/leaderboard-members/{memberId}/kudos?profile={profile}";

    private static async Task AssertNoContentAsync(
        Viewer viewer, HttpMethod method, Guid memberId, string profile = Backend)
    {
        var response = await SendAsync(viewer, method, Path(memberId, profile));
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    private async Task<List<LeaderboardKudos>> RowsAsync()
    {
        await using var db = Factory.CreateDbContext();
        return await db.LeaderboardKudos.IgnoreQueryFilters().AsNoTracking().ToListAsync(Ct);
    }

    /// <summary>Kudos that <paramref name="senderId"/> sent today to <paramref name="count"/> other users.</summary>
    private async Task SeedSentAsync(Guid senderId, int count)
    {
        await using var db = Factory.CreateDbContext();
        var suffix = Guid.NewGuid().ToString("N");
        var week = LeaderboardRules.WeekStart(DateTimeOffset.UtcNow);
        await db.Database.ExecuteSqlAsync(
            $"""
            WITH added AS (
              INSERT INTO users (id, email, created_at, updated_at)
              SELECT gen_random_uuid(), 'k' || n || '-' || {suffix} || '@example.test', now(), now()
              FROM generate_series(1, {count}) n
              RETURNING id)
            INSERT INTO leaderboard_kudos (giver_user_id, receiver_user_id, career_profile_key, week_start, created_at)
            SELECT {senderId}, id, {Backend}, {week}, now() FROM added
            """, Ct);
    }
}
