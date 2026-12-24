using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Leaderboards;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Leaderboards;

[Collection("api")]
public sealed class BoardTests(ApiFactory factory) : LeaderboardTestData(factory)
{
    private static Task<JsonElement> BoardAsync(Viewer viewer, string query = "", string profile = Backend) =>
        GetAsync(viewer, $"/api/v1/leaderboards/{profile}{query}");

    private static Task<JsonElement> CardAsync(Viewer viewer, Guid memberId) =>
        GetAsync(viewer, $"/api/v1/leaderboard-members/{memberId}");

    private static List<JsonElement> Rows(JsonElement board) => [.. board.GetProperty("rows").EnumerateArray()];

    private static string[] Names(JsonElement board) =>
        [.. Rows(board).Select(row => row.GetProperty("name").GetString()!)];

    private static int Int(JsonElement element, string property) => element.GetProperty(property).GetInt32();

    private static string? Text(JsonElement element, string property) => element.GetProperty(property).GetString();

    private static int? Rank(JsonElement row) =>
        row.GetProperty("rank").ValueKind == JsonValueKind.Null ? null : row.GetProperty("rank").GetInt32();

    [Fact]
    public async Task Board_orders_by_points_then_time_then_name()
    {
        var viewer = await SignInMemberAsync();
        var now = ThisWeek();
        await SeedScoreAsync((await SeedMemberAsync("Later")).UserId, 30, now);
        await SeedScoreAsync((await SeedMemberAsync("Earlier")).UserId, 30, now.AddSeconds(-5));
        await SeedScoreAsync((await SeedMemberAsync("Top")).UserId, 40, now);

        var board = await BoardAsync(viewer);

        Assert.Equal(["Top", "Earlier", "Later"], Names(board));
        Assert.Equal([1, 2, 3], Rows(board).Select(row => Int(row, "rank")));
        Assert.Equal((Backend, "week", "all"), (Text(board, "profileKey"), Text(board, "window"), Text(board, "level")));
        Assert.Equal(".NET Backend Engineer", Text(board, "profileName"));
    }

    [Fact]
    public async Task Equal_points_and_time_share_a_rank()
    {
        var viewer = await SignInMemberAsync();
        var at = DateTimeOffset.UtcNow;
        foreach (var name in new[] { "bravo", "Alpha" })
        {
            await SeedScoreAsync((await SeedMemberAsync(name)).UserId, 10, at);
        }

        await SeedScoreAsync((await SeedMemberAsync("Charlie")).UserId, 5, at);

        var board = await BoardAsync(viewer);

        Assert.Equal(["Alpha", "bravo", "Charlie"], Names(board));
        Assert.Equal([1, 1, 3], Rows(board).Select(row => Int(row, "rank")));
    }

    [Fact]
    public async Task Week_window_excludes_last_week_and_All_includes_it()
    {
        var viewer = await SignInMemberAsync();
        var member = await SeedMemberAsync("Old Pass");
        await SeedScoreAsync(member.UserId, 10, DateTimeOffset.UtcNow.AddDays(-7));

        Assert.Empty(Rows(await BoardAsync(viewer)));
        var all = await BoardAsync(viewer, "?window=all");
        Assert.Equal(10, Int(Assert.Single(Rows(all)), "points"));
    }

    [Fact]
    public async Task Level_tab_counts_only_that_level()
    {
        var viewer = await SignInMemberAsync();
        var member = await SeedMemberAsync("Leveled", points: 10);
        await SeedScoreAsync(member.UserId, 80, level: "senior");
        await SeedScoreAsync(member.UserId, 50, level: "junior");

        Assert.Equal(140, Int(Assert.Single(Rows(await BoardAsync(viewer))), "points"));
        Assert.Equal(80, Int(Assert.Single(Rows(await BoardAsync(viewer, "?level=senior"))), "points"));
        Assert.Empty(Rows(await BoardAsync(viewer, "?level=architect")));
    }

    [Fact]
    public async Task Fourth_interview_of_a_week_does_not_count_on_the_board()
    {
        var viewer = await SignInMemberAsync();
        var member = await SeedMemberAsync("Busy");
        foreach (var points in new[] { 90, 80, 70, 60 })
        {
            await SeedScoreAsync(member.UserId, points, level: "mid");
        }

        Assert.Equal(240, Int(Assert.Single(Rows(await BoardAsync(viewer))), "points"));
    }

    [Fact]
    public async Task Fourth_rival_bonus_of_a_week_does_not_count_on_the_board()
    {
        var viewer = await SignInMemberAsync();
        var member = await SeedMemberAsync("Rival");
        for (var index = 0; index < 4; index++)
        {
            await SeedScoreAsync(member.UserId, 5, source: ScoreSources.RivalBonus);
        }

        Assert.Equal(15, Int(Assert.Single(Rows(await BoardAsync(viewer))), "points"));
    }

    [Fact]
    public async Task Viewer_below_top_50_is_in_Viewer_not_in_Rows()
    {
        var viewer = await SignInMemberAsync(points: 5);
        for (var index = 0; index < 51; index++)
        {
            await SeedMemberAsync($"Member {index}x", points: 10);
        }

        var board = await BoardAsync(viewer);

        Assert.Equal(50, Rows(board).Count);
        Assert.DoesNotContain(viewer.Name, Names(board));
        var row = board.GetProperty("viewer").GetProperty("row");
        Assert.Equal(52, Int(row, "rank"));
        Assert.True(row.GetProperty("isViewer").GetBoolean());
    }

    [Fact]
    public async Task Zero_point_viewer_has_null_rank_and_is_not_in_Rows()
    {
        var viewer = await SignInMemberAsync();
        await SeedMemberAsync("Scorer", points: 10);

        var board = await BoardAsync(viewer);

        Assert.Equal(["Scorer"], Names(board));
        Assert.Equal("listed", Text(board, "viewerState"));
        var mine = board.GetProperty("viewer");
        Assert.Null(Rank(mine.GetProperty("row")));
        Assert.Equal(0, Int(mine.GetProperty("row"), "points"));
        Assert.Equal(JsonValueKind.Null, mine.GetProperty("nextAbove").ValueKind);
    }

    [Fact]
    public async Task Hidden_member_is_absent_for_others_and_sees_own_row_as_Hidden()
    {
        var hidden = await SignInMemberAsync(points: 30, visible: false);
        var other = await SignInAsync();
        await JoinAsync(new Seeded(other.UserId, other.MemberId, "Other Viewer", other.Email));
        await SeedScoreAsync(other.UserId, 10);

        Assert.Equal(["Other Viewer"], Names(await BoardAsync(other)));

        var board = await BoardAsync(hidden);
        Assert.Equal(["Other Viewer"], Names(board));
        Assert.Equal("hidden", Text(board, "viewerState"));
        var mine = board.GetProperty("viewer");
        Assert.True(mine.GetProperty("hidden").GetBoolean());
        Assert.Equal(1, Int(mine.GetProperty("row"), "rank"));
        Assert.Equal(30, Int(mine.GetProperty("row"), "points"));
    }

    [Fact]
    public async Task Profile_switch_off_and_unselected_profile_hide_the_member()
    {
        var viewer = await SignInMemberAsync();
        await SeedMemberAsync("Switched Off", points: 10, hiddenProfile: Backend);
        await SeedMemberAsync("Not Selected", points: 10, selected: [Ai]);
        await SeedMemberAsync("Shown", points: 10, hiddenProfile: Ai);

        Assert.Equal(["Shown"], Names(await BoardAsync(viewer)));
    }

    [Fact]
    public async Task Unconfirmed_member_is_absent()
    {
        var viewer = await SignInMemberAsync();
        await SeedMemberAsync("Unconfirmed", points: 10, confirmed: false);

        Assert.Empty(Rows(await BoardAsync(viewer)));
    }

    [Fact]
    public async Task ViewerState_is_no_member_without_a_row()
    {
        var viewer = await SignInAsync();
        await SeedScoreAsync(viewer.UserId, 10);

        var board = await BoardAsync(viewer);

        Assert.Equal("no_member", Text(board, "viewerState"));
        Assert.Equal(JsonValueKind.Null, board.GetProperty("viewer").ValueKind);
        Assert.Empty(Rows(board));
    }

    [Fact]
    public async Task ViewerState_is_not_selected()
    {
        var viewer = await SignInMemberAsync(points: 10, selected: [Ai]);

        var board = await BoardAsync(viewer);

        Assert.Equal("not_selected", Text(board, "viewerState"));
        Assert.Equal(JsonValueKind.Null, board.GetProperty("viewer").ValueKind);
        Assert.Empty(Rows(board));
    }

    [Fact]
    public async Task NextAbove_gives_the_gap_and_is_null_at_rank_1()
    {
        var viewer = await SignInMemberAsync(points: 10);
        await SeedMemberAsync("Far", points: 40);
        await SeedMemberAsync("Near", points: 22);
        await SeedMemberAsync("Same", points: 10);

        var above = (await BoardAsync(viewer)).GetProperty("viewer").GetProperty("nextAbove");

        Assert.Equal((12, "Near"), (Int(above, "points"), Text(above, "name")));
        await SeedScoreAsync(viewer.UserId, 50);
        Assert.Equal(
            JsonValueKind.Null,
            (await BoardAsync(viewer)).GetProperty("viewer").GetProperty("nextAbove").ValueKind);
    }

    [Fact]
    public async Task Tier_uses_all_time_points_on_a_week_board()
    {
        var viewer = await SignInMemberAsync();
        var member = await SeedMemberAsync("Veteran", points: 10);
        await SeedScoreAsync(member.UserId, 70, DateTimeOffset.UtcNow.AddDays(-14));

        var row = Assert.Single(Rows(await BoardAsync(viewer)));

        Assert.Equal((10, "Silver"), (Int(row, "points"), Text(row, "tier")));
    }

    [Fact]
    public async Task Card_of_hidden_or_unknown_member_is_404()
    {
        var viewer = await SignInMemberAsync();
        var hidden = await SeedMemberAsync("Hidden", points: 10, visible: false);
        var switchedOff = await SeedMemberAsync("Off", points: 10, hiddenProfile: Backend);
        var unconfirmed = await SeedMemberAsync("Waiting", points: 10, confirmed: false);

        foreach (var id in new[] { hidden.MemberId, switchedOff.MemberId, unconfirmed.MemberId, Guid.NewGuid() })
        {
            await AssertProblemAsync(
                viewer, $"/api/v1/leaderboard-members/{id}", HttpStatusCode.NotFound, "MEMBER_NOT_FOUND");
        }
    }

    [Fact]
    public async Task Own_card_is_readable_when_hidden()
    {
        var viewer = await SignInMemberAsync(points: 10, visible: false, hiddenProfile: Backend);

        var card = await CardAsync(viewer, viewer.MemberId);

        Assert.True(card.GetProperty("isViewer").GetBoolean());
        var profile = Assert.Single(card.GetProperty("profiles").EnumerateArray());
        Assert.Equal(Backend, Text(profile, "profileKey"));
        Assert.Equal((10, 1), (Int(profile.GetProperty("all"), "points"), Int(profile.GetProperty("all"), "rank")));
        Assert.Equal(("Bronze", "Silver", 70),
            (Text(profile, "tier"), Text(profile, "nextTier"), Int(profile, "pointsToNextTier")));
    }

    [Fact]
    public async Task Card_counts_only_counted_events()
    {
        var viewer = await SignInMemberAsync();
        var member = await SeedMemberAsync("Carded", points: 10);
        foreach (var points in new[] { 90, 80, 70, 60 })
        {
            await SeedScoreAsync(member.UserId, points, level: "mid");
        }

        // 00:30 on 1 December in Manila.
        var joined = new DateTimeOffset(2026, 11, 30, 16, 30, 0, TimeSpan.Zero);
        await using (var db = Factory.CreateDbContext())
        {
            await db.LeaderboardMembers.IgnoreQueryFilters().Where(row => row.UserId == member.UserId)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.CreatedAt, joined), Ct);
        }

        var card = await CardAsync(viewer, member.MemberId);

        Assert.Equal("Carded", Text(card, "name"));
        Assert.False(card.GetProperty("isViewer").GetBoolean());
        Assert.Equal("2026-12", Text(card, "joinedMonth"));
        var profile = Assert.Single(card.GetProperty("profiles").EnumerateArray());
        Assert.Equal((1, 3), (Int(profile, "codingPasses"), Int(profile, "interviews")));
        Assert.Equal((250, 1), (Int(profile.GetProperty("week"), "points"), Int(profile.GetProperty("week"), "rank")));
        Assert.Equal("Silver", Text(profile, "tier"));
        // Only the owner sees the next tier.
        Assert.Equal(JsonValueKind.Null, profile.GetProperty("nextTier").ValueKind);
        Assert.Equal(JsonValueKind.Null, profile.GetProperty("pointsToNextTier").ValueKind);
    }

    [Fact]
    public async Task Card_of_listed_member_with_0_points_is_200()
    {
        var viewer = await SignInMemberAsync();
        var member = await SeedMemberAsync("Newcomer");

        var profile = Assert.Single((await CardAsync(viewer, member.MemberId)).GetProperty("profiles").EnumerateArray());

        Assert.Equal(0, Int(profile.GetProperty("all"), "points"));
        Assert.Null(Rank(profile.GetProperty("all")));
    }

    [Fact]
    public async Task Board_and_card_never_contain_unchosen_email_google_name_user_id()
    {
        var viewer = await SignInMemberAsync();
        var member = await SeedUserAsync("Private Person", googleName: "Secret Google Name");
        await JoinAsync(member);
        await SeedScoreAsync(member.UserId, 10);

        foreach (var path in new[]
        {
            $"/api/v1/leaderboards/{Backend}",
            $"/api/v1/leaderboard-members/{member.MemberId}",
        })
        {
            var response = await viewer.Client.GetAsync(path, Ct);
            Assert.True(response.Headers.CacheControl!.NoStore);
            var body = await response.Content.ReadAsStringAsync(Ct);
            Assert.Contains("Private Person", body);
            Assert.DoesNotContain(member.Email, body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Secret Google Name", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(member.UserId.ToString(), body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("userId", body, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Board_and_card_show_the_chosen_name_or_the_generated_name()
    {
        var viewer = await SignInMemberAsync();
        var members = new List<(Seeded Member, string Option, string? Google)>();
        foreach (var (option, google) in new (string, string?)[]
        {
            ("generated", "Hidden One"), ("email", "Hidden Two"), ("google_name", "Shown Google"),
            ("google_name", ""), ("google_name", null),
        })
        {
            var member = await SeedUserAsync($"Nick {members.Count}x", google);
            await JoinAsync(member, nameOption: option);
            await SeedScoreAsync(member.UserId, 10);
            members.Add((member, option, google));
        }

        var board = await BoardAsync(viewer);

        await using var db = Factory.CreateDbContext();
        foreach (var (member, option, google) in members)
        {
            var generated = (await db.LeaderboardMembers.IgnoreQueryFilters()
                .SingleAsync(row => row.UserId == member.UserId, Ct)).GeneratedName;
            var expected = option == "email" ? member.Email
                : option == "google_name" && google is { Length: > 0 } ? google
                : generated;
            var row = Rows(board).Single(row => row.GetProperty("memberId").GetGuid() == member.MemberId);
            Assert.Equal(expected, Text(row, "name"));
            var card = await CardAsync(viewer, member.MemberId);
            Assert.Equal(expected, Text(card, "name"));
            var body = board.GetRawText() + card.GetRawText();
            Assert.DoesNotContain("Hidden One", body);
            Assert.DoesNotContain("Hidden Two", body);
            if (option != "email")
            {
                Assert.DoesNotContain(member.Email, body);
            }
        }
    }

    [Fact]
    public async Task Board_totals_follow_the_counted_rule()
    {
        var viewer = await SignInMemberAsync();
        var member = await SeedMemberAsync("Counted", points: 10);
        var now = ThisWeek();
        // This week: the earlier of the two 70s counts, and the 60 does not.
        await SeedScoreAsync(member.UserId, 90, now, "senior");
        await SeedScoreAsync(member.UserId, 80, now, "mid");
        await SeedScoreAsync(member.UserId, 70, now.AddSeconds(-10), "junior");
        await SeedScoreAsync(member.UserId, 70, now.AddSeconds(-5), "architect");
        await SeedScoreAsync(member.UserId, 60, now, "senior");
        // Last week has its own three.
        foreach (var points in new[] { 100, 100, 100 })
        {
            await SeedScoreAsync(member.UserId, points, now.AddDays(-7), "senior");
        }

        await SeedScoreAsync(member.UserId, 50, now.AddDays(-7), "mid");
        await SeedScoreAsync(member.UserId, 100, now, "senior", Ai);

        async Task<int> PointsAsync(string query) =>
            Rows(await BoardAsync(viewer, query)).Sum(row => Int(row, "points"));

        Assert.Equal(250, await PointsAsync(""));
        Assert.Equal(550, await PointsAsync("?window=all"));
        Assert.Equal(90, await PointsAsync("?level=senior"));
        Assert.Equal(70, await PointsAsync("?level=junior"));
        Assert.Equal(0, await PointsAsync("?level=architect"));
        Assert.Equal(390, await PointsAsync("?window=all&level=senior"));
        Assert.Equal(80, await PointsAsync("?window=all&level=mid"));
        var profile = Assert.Single((await CardAsync(viewer, member.MemberId)).GetProperty("profiles").EnumerateArray());
        Assert.Equal((1, 6), (Int(profile, "codingPasses"), Int(profile, "interviews")));
    }

    [Fact]
    public async Task Unknown_query_key_or_value_is_400()
    {
        var viewer = await SignInAsync();

        foreach (var query in new[] { "?filter=friends", "?sort=name", "?window=month", "?level=ai_assessed", "?window=week&window=all" })
        {
            await AssertProblemAsync(
                viewer, $"/api/v1/leaderboards/{Backend}{query}", HttpStatusCode.BadRequest, "INVALID_QUERY");
        }
    }

    [Fact]
    public async Task Unknown_or_inactive_profile_is_404()
    {
        var viewer = await SignInAsync();
        await AssertProblemAsync(
            viewer, "/api/v1/leaderboards/no-such-profile", HttpStatusCode.NotFound, "CAREER_PROFILE_NOT_FOUND");

        await using var db = Factory.CreateDbContext();
        var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == Ai, Ct);
        var status = profile.LifecycleStatus;
        try
        {
            profile.LifecycleStatus = "retired";
            await db.SaveChangesAsync(Ct);

            await AssertProblemAsync(
                viewer, $"/api/v1/leaderboards/{Ai}", HttpStatusCode.NotFound, "CAREER_PROFILE_NOT_FOUND");
        }
        finally
        {
            profile.LifecycleStatus = status;
            await db.SaveChangesAsync(Ct);
        }
    }

    [Fact]
    public async Task Score_events_page_20_newest_first_with_counted_flag()
    {
        var viewer = await SignInAsync();
        var now = DateTimeOffset.UtcNow;
        for (var index = 0; index < 19; index++)
        {
            await SeedScoreAsync(viewer.UserId, 10, now.AddMinutes(-index));
        }

        // Four Interviews at one moment in one week: the lowest does not count.
        var older = now.AddDays(-14);
        foreach (var points in new[] { 90, 80, 70, 60 })
        {
            await SeedScoreAsync(viewer.UserId, points, older, "mid");
        }

        var first = await GetAsync(viewer, "/api/v1/leaderboard/me/score-events");
        var cursor = first.GetProperty("nextCursor").GetString();
        var second = await GetAsync(viewer, $"/api/v1/leaderboard/me/score-events?cursor={Uri.EscapeDataString(cursor!)}");

        var items = first.GetProperty("items").EnumerateArray()
            .Concat(second.GetProperty("items").EnumerateArray()).ToList();
        Assert.Equal(20, first.GetProperty("items").GetArrayLength());
        Assert.Equal(3, second.GetProperty("items").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, second.GetProperty("nextCursor").ValueKind);
        Assert.Equal(23, items.Select(item => Text(item, "id")).Distinct().Count());
        var times = items.Select(item => item.GetProperty("earnedAt").GetDateTimeOffset()).ToList();
        Assert.Equal(times.OrderByDescending(time => time), times);
        Assert.Equal([60], items.Where(item => !item.GetProperty("counted").GetBoolean()).Select(item => Int(item, "points")));
        Assert.Equal(("coding_pass", Backend, ".NET Backend Engineer"),
            (Text(items[0], "source"), Text(items[0], "careerProfileKey"), Text(items[0], "careerProfileName")));

        await AssertProblemAsync(
            viewer, "/api/v1/leaderboard/me/score-events?cursor=nonsense", HttpStatusCode.BadRequest, "INVALID_CURSOR");
    }

    [Fact]
    public async Task Routes_require_finished_onboarding()
    {
        var viewer = await SignInAsync(completeOnboarding: false);

        foreach (var path in new[]
        {
            $"/api/v1/leaderboards/{Backend}",
            $"/api/v1/leaderboard-members/{Guid.NewGuid()}",
            "/api/v1/leaderboard/me/score-events",
        })
        {
            await AssertProblemAsync(viewer, path, HttpStatusCode.Forbidden, "ONBOARDING_REQUIRED");
        }
    }

    [Fact]
    public async Task Finishing_onboarding_without_the_notice_publishes_nothing()
    {
        var other = await SignInAsync();
        await SeedScoreAsync(other.UserId, 10);
        var viewer = await SignInMemberAsync();

        Assert.Empty(Rows(await BoardAsync(viewer)));
    }

    [Fact]
    public async Task Two_users_see_only_their_own_score_events()
    {
        var first = await SignInAsync();
        var second = await SignInAsync();
        await SeedScoreAsync(first.UserId, 10);

        var view = await GetAsync(second, "/api/v1/leaderboard/me/score-events");

        Assert.Empty(view.GetProperty("items").EnumerateArray());
    }
}
