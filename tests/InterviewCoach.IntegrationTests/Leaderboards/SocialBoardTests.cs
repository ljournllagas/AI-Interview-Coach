using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Leaderboards;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Leaderboards;

[Collection("api")]
public sealed class SocialBoardTests(ApiFactory factory) : LeaderboardTestData(factory)
{
    [Fact]
    public async Task Block_hides_each_from_the_other_on_board_and_card()
    {
        var one = await SignInMemberAsync(points: 30, name: "One");
        var two = await SignInMemberAsync(points: 20, name: "Two");
        var third = await SeedMemberAsync("Third", points: 10);

        await SucceedAsync(one, HttpMethod.Put, $"{Card(two.MemberId)}/block");

        Assert.Equal(["One", "Third"], Names(await BoardAsync(one)));
        Assert.Equal(["Two", "Third"], Names(await BoardAsync(two)));
        await AssertProblemAsync(one, Card(two.MemberId), HttpStatusCode.NotFound, "MEMBER_NOT_FOUND");
        await AssertProblemAsync(two, Card(one.MemberId), HttpStatusCode.NotFound, "MEMBER_NOT_FOUND");
        await AssertProblemAsync(
            await SendAsync(one, HttpMethod.Post, $"{Card(two.MemberId)}/report", new { name = "Two" }),
            HttpStatusCode.NotFound, "MEMBER_NOT_FOUND");
        await AssertProblemAsync(
            await SendAsync(two, HttpMethod.Post, $"{Card(one.MemberId)}/report", new { name = "One" }),
            HttpStatusCode.NotFound, "MEMBER_NOT_FOUND");
        await GetAsync(two, Card(third.MemberId));
    }

    [Fact]
    public async Task Blocked_member_keeps_their_rank_so_numbers_skip()
    {
        var (viewer, members) = await LadderAsync();

        await SucceedAsync(viewer, HttpMethod.Put, $"{Card(members[1].MemberId)}/block");

        var board = await BoardAsync(viewer);
        Assert.Equal(["Ada", "Cy", "Viewer"], Names(board));
        Assert.Equal([1, 3, 4], Ranks(board));
    }

    [Fact]
    public async Task NextAbove_skips_a_blocked_member()
    {
        var (viewer, members) = await LadderAsync();

        await SucceedAsync(viewer, HttpMethod.Put, $"{Card(members[2].MemberId)}/block");

        var above = (await BoardAsync(viewer)).GetProperty("viewer").GetProperty("nextAbove");
        Assert.Equal(("Bo", 15), (above.GetProperty("name").GetString(), above.GetProperty("points").GetInt32()));
    }

    [Fact]
    public async Task Following_filter_shows_viewer_and_followed_with_board_ranks()
    {
        var (viewer, members) = await LadderAsync();

        Assert.Equal(["Viewer"], Names(await BoardAsync(viewer, "?filter=following")));

        await SucceedAsync(viewer, HttpMethod.Put, $"{Card(members[2].MemberId)}/follow");

        var board = await BoardAsync(viewer, "?filter=following");
        Assert.Equal(["Cy", "Viewer"], Names(board));
        Assert.Equal([3, 4], Ranks(board));
        Assert.Equal(4, Names(await BoardAsync(viewer, "?filter=all")).Count);
    }

    [Fact]
    public async Task Following_filter_leaves_out_hidden_members_and_a_hidden_viewer()
    {
        var ada = await SeedMemberAsync("Ada", points: 30);
        var viewer = await SignInMemberAsync(points: 5);
        await SucceedAsync(viewer, HttpMethod.Put, $"{Card(ada.MemberId)}/follow");
        await using var db = Factory.CreateDbContext();

        await db.Database.ExecuteSqlAsync(
            $"UPDATE leaderboard_members SET visible = FALSE WHERE user_id = {viewer.UserId}", Ct);
        Assert.Equal(["Ada"], Names(await BoardAsync(viewer, "?filter=following")));

        await db.Database.ExecuteSqlAsync(
            $"UPDATE leaderboard_members SET visible = FALSE WHERE user_id = {ada.UserId}", Ct);
        Assert.Empty(Names(await BoardAsync(viewer, "?filter=following")));
    }

    [Fact]
    public async Task Following_filter_shows_a_followed_member_below_rank_50()
    {
        var viewer = await SignInMemberAsync();
        for (var index = 0; index < LeaderboardRules.BoardSize; index++)
        {
            await SeedMemberAsync($"Top {index}", points: 100);
        }

        var last = await SeedMemberAsync("Last", points: 1);
        await SucceedAsync(viewer, HttpMethod.Put, $"{Card(last.MemberId)}/follow");

        Assert.DoesNotContain("Last", Names(await BoardAsync(viewer)));
        var board = await BoardAsync(viewer, "?filter=following");
        Assert.Equal(["Last"], Names(board));
        Assert.Equal([LeaderboardRules.BoardSize + 1], Ranks(board));
    }

    [Fact]
    public async Task Rows_and_card_show_kudos_of_this_week_only()
    {
        var viewer = await SignInMemberAsync(points: 5, selected: [Backend, Ai]);
        var other = await SignInMemberAsync(name: "Other", selected: [Backend, Ai]);
        var ada = await SeedMemberAsync("Ada", points: 30, selected: [Backend, Ai]);
        await SucceedAsync(other, HttpMethod.Post, $"{Card(ada.MemberId)}/kudos?profile={Ai}");
        await SucceedAsync(viewer, HttpMethod.Post, $"{Card(ada.MemberId)}/kudos?profile={Backend}");
        await SucceedAsync(other, HttpMethod.Post, $"{Card(viewer.MemberId)}/kudos?profile={Backend}");
        await using (var db = Factory.CreateDbContext())
        {
            var lastWeek = LeaderboardRules.WeekStart(DateTimeOffset.UtcNow).AddDays(-7);
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO leaderboard_kudos (giver_user_id, receiver_user_id, career_profile_key, week_start, created_at)
                VALUES ({other.UserId}, {ada.UserId}, {Backend}, {lastWeek}, now())
                """, Ct);
        }

        foreach (var window in new[] { "week", "all" })
        {
            var board = await BoardAsync(viewer, $"?window={window}");
            Assert.Equal([1, 1], board.GetProperty("rows").EnumerateArray().Select(row => row.GetProperty("kudos").GetInt32()));
            Assert.Equal(1, board.GetProperty("viewer").GetProperty("row").GetProperty("kudos").GetInt32());
        }

        var profiles = (await GetAsync(viewer, Card(ada.MemberId))).GetProperty("profiles").EnumerateArray()
            .ToDictionary(row => row.GetProperty("profileKey").GetString()!, row => row.GetProperty("kudos").GetInt32());
        Assert.Equal((1, 1), (profiles[Backend], profiles[Ai]));
    }

    [Fact]
    public async Task Kudos_count_stays_after_a_block()
    {
        var receiver = await SignInMemberAsync(points: 30, name: "Receiver");
        var sender = await SignInMemberAsync(points: 10, name: "Sender");
        await SucceedAsync(sender, HttpMethod.Post, $"{Card(receiver.MemberId)}/kudos?profile={Backend}");

        await SucceedAsync(receiver, HttpMethod.Put, $"{Card(sender.MemberId)}/block");

        var row = (await BoardAsync(receiver)).GetProperty("viewer").GetProperty("row");
        Assert.Equal(1, row.GetProperty("kudos").GetInt32());
    }

    [Fact]
    public async Task Card_shows_Following_and_KudosSent_for_the_viewer()
    {
        var viewer = await SignInMemberAsync(selected: [Backend, Ai]);
        var other = await SignInMemberAsync(name: "Other");
        var ada = await SeedMemberAsync("Ada", selected: [Backend, Ai]);

        Assert.Equal((false, false, false), await FlagsAsync(viewer, ada.MemberId));

        await SucceedAsync(viewer, HttpMethod.Put, $"{Card(ada.MemberId)}/follow");
        await SucceedAsync(viewer, HttpMethod.Post, $"{Card(ada.MemberId)}/kudos?profile={Backend}");

        Assert.Equal((true, true, false), await FlagsAsync(viewer, ada.MemberId));
        var seen = await GetAsync(other, Card(ada.MemberId));
        Assert.False(seen.GetProperty("following").GetBoolean());
        Assert.All(
            seen.GetProperty("profiles").EnumerateArray().ToList(),
            row => Assert.False(row.GetProperty("kudosSent").GetBoolean()));
        Assert.Equal((false, false, false), await FlagsAsync(viewer, viewer.MemberId));
    }

    [Fact]
    public async Task Unknown_filter_value_returns_400()
    {
        var viewer = await SignInMemberAsync();

        await AssertProblemAsync(
            viewer, $"/api/v1/leaderboards/{Backend}?filter=friends", HttpStatusCode.BadRequest, "INVALID_QUERY");
    }

    [Fact]
    public async Task Board_and_card_hold_no_user_id_email_or_google_name()
    {
        var viewer = await SignInMemberAsync();
        var member = await SeedUserAsync("Nick", googleName: "Grace Google");
        await JoinAsync(member);
        await SeedScoreAsync(member.UserId, 10);
        await SucceedAsync(viewer, HttpMethod.Put, $"{Card(member.MemberId)}/follow");
        await SucceedAsync(viewer, HttpMethod.Post, $"{Card(member.MemberId)}/kudos?profile={Backend}");

        foreach (var path in new[]
        {
            $"/api/v1/leaderboards/{Backend}", $"/api/v1/leaderboards/{Backend}?filter=following", Card(member.MemberId),
        })
        {
            var text = (await GetAsync(viewer, path)).GetRawText();
            Assert.Contains("Nick", text);
            foreach (var secret in new[] { member.UserId.ToString(), viewer.UserId.ToString(), member.Email, "Grace Google" })
            {
                Assert.DoesNotContain(secret, text);
            }
        }
    }

    private async Task<(Viewer Viewer, Seeded[] Members)> LadderAsync()
    {
        var members = new[]
        {
            await SeedMemberAsync("Ada", points: 30),
            await SeedMemberAsync("Bo", points: 20),
            await SeedMemberAsync("Cy", points: 10),
        };
        return (await SignInMemberAsync(points: 5), members);
    }

    private static string Card(Guid memberId) => $"/api/v1/leaderboard-members/{memberId}";

    private static Task<JsonElement> BoardAsync(Viewer viewer, string query = "") =>
        GetAsync(viewer, $"/api/v1/leaderboards/{Backend}{query}");

    private static List<string> Names(JsonElement board) =>
        board.GetProperty("rows").EnumerateArray().Select(row => row.GetProperty("name").GetString()!).ToList();

    private static List<int> Ranks(JsonElement board) =>
        board.GetProperty("rows").EnumerateArray().Select(row => row.GetProperty("rank").GetInt32()).ToList();

    private static async Task SucceedAsync(Viewer viewer, HttpMethod method, string path) =>
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(viewer, method, path)).StatusCode);

    private static async Task<(bool Following, bool BackendSent, bool AiSent)> FlagsAsync(Viewer viewer, Guid memberId)
    {
        var card = await GetAsync(viewer, Card(memberId));
        var sent = card.GetProperty("profiles").EnumerateArray().ToDictionary(
            row => row.GetProperty("profileKey").GetString()!, row => row.GetProperty("kudosSent").GetBoolean());
        return (card.GetProperty("following").GetBoolean(), sent[Backend], sent.GetValueOrDefault(Ai));
    }
}
