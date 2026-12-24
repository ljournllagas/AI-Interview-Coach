using System.Net;
using System.Text.Json;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Leaderboards;

[Collection("api")]
public sealed class NameReportTests(ApiFactory factory) : LeaderboardTestData(factory)
{
    private const string BlockedByReports = "Other users reported this name. You cannot select it again.";

    private static Task<HttpResponseMessage> ReportAsync(Viewer reporter, Guid memberId, string name) =>
        ApiClient.SendAsync(
            reporter.Client, HttpMethod.Post, $"/api/v1/leaderboard-members/{memberId}/report", reporter.Token, new { name });

    private static Task<HttpResponseMessage> SaveAsync(Viewer viewer, object body) =>
        ApiClient.SendAsync(viewer.Client, HttpMethod.Put, "/api/v1/leaderboard/me", viewer.Token, body);

    private async Task<List<Viewer>> ReportersAsync(int count)
    {
        var reporters = new List<Viewer>();
        for (var index = 0; index < count; index++)
        {
            reporters.Add(await SignInAsync());
        }

        return reporters;
    }

    private async Task ReportThreeTimesAsync(Guid memberId, string name)
    {
        foreach (var reporter in await ReportersAsync(3))
        {
            Assert.Equal(HttpStatusCode.NoContent, (await ReportAsync(reporter, memberId, name)).StatusCode);
        }
    }

    private async Task<Viewer> TargetAsync(string nameOption = "nickname", string? googleName = null)
    {
        var target = await SignInAsync();
        await JoinAsync(
            new Seeded(target.UserId, target.MemberId, "Rude Name", target.Email), nameOption: nameOption);
        await using var db = Factory.CreateDbContext();
        await db.Users.Where(user => user.Id == target.UserId)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.GoogleName, googleName), Ct);
        return target with { Name = "Rude Name" };
    }

    [Fact]
    public async Task Report_returns_204_and_a_repeat_counts_once()
    {
        var target = await TargetAsync();
        var reporters = await ReportersAsync(2);

        foreach (var reporter in new[] { reporters[0], reporters[0], reporters[0], reporters[1] })
        {
            Assert.Equal(HttpStatusCode.NoContent, (await ReportAsync(reporter, target.MemberId, target.Name)).StatusCode);
        }

        var me = await GetAsync(target, "/api/v1/leaderboard/me");
        Assert.Equal("Rude Name", me.GetProperty("displayName").GetString());
        Assert.False(me.GetProperty("nameResetPending").GetBoolean());
        await using var db = Factory.CreateDbContext();
        Assert.Equal(2, await db.LeaderboardNameReports.IgnoreQueryFilters()
            .CountAsync(row => row.ReportedUserId == target.UserId, Ct));
    }

    [Fact]
    public async Task Own_name_is_400()
    {
        var target = await TargetAsync();

        var response = await ReportAsync(target, target.MemberId, target.Name);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("CANNOT_REPORT_SELF", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Changed_name_is_409_NAME_CHANGED()
    {
        var target = await TargetAsync();
        var reporter = await SignInAsync();

        var response = await ReportAsync(reporter, target.MemberId, "An Older Name");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("NAME_CHANGED", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Hidden_or_unknown_member_is_404()
    {
        var reporter = await SignInAsync();
        var hidden = await SeedMemberAsync("Hidden One", visible: false);
        var switchedOff = await SeedMemberAsync("Off One", hiddenProfile: Backend);

        foreach (var (id, name) in new[]
        {
            (hidden.MemberId, hidden.Name), (switchedOff.MemberId, switchedOff.Name), (Guid.NewGuid(), "Nobody"),
        })
        {
            var response = await ReportAsync(reporter, id, name);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("MEMBER_NOT_FOUND", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task Third_reporter_resets_and_blocks_nickname()
    {
        var target = await TargetAsync();
        var before = (await GetAsync(target, "/api/v1/leaderboard/me")).GetProperty("generatedName").GetString();

        await ReportThreeTimesAsync(target.MemberId, target.Name);

        var me = await GetAsync(target, "/api/v1/leaderboard/me");
        Assert.Equal("generated", me.GetProperty("nameOption").GetString());
        Assert.True(me.GetProperty("nameResetPending").GetBoolean());
        Assert.NotEqual(before, me.GetProperty("generatedName").GetString());
        Assert.Equal(me.GetProperty("generatedName").GetString(), me.GetProperty("displayName").GetString());
        Assert.Equal(JsonValueKind.Null, me.GetProperty("nickname").ValueKind);
        var again = await SaveAsync(target, new { nameOption = "nickname", nickname = "RUDE name" });
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Equal(BlockedByReports, (await ApiClient.ReadJson(again)).GetProperty("detail").GetString());
        await using var db = Factory.CreateDbContext();
        var member = await db.LeaderboardMembers.IgnoreQueryFilters().SingleAsync(row => row.UserId == target.UserId, Ct);
        Assert.Equal(["rude name"], member.BlockedNicknames);
        Assert.Equal(0, member.NameChangeCount);
        Assert.False(member.GoogleNameBlocked);
        Assert.False(member.EmailBlocked);
    }

    [Fact]
    public async Task A_change_of_letter_case_does_not_restart_the_count()
    {
        var target = await TargetAsync();
        var reporters = await ReportersAsync(3);
        await ReportAsync(reporters[0], target.MemberId, target.Name);
        await ReportAsync(reporters[1], target.MemberId, target.Name);
        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(target, new { nickname = "rude name" })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await ReportAsync(reporters[2], target.MemberId, "rude name")).StatusCode);

        var me = await GetAsync(target, "/api/v1/leaderboard/me");
        Assert.True(me.GetProperty("nameResetPending").GetBoolean());
    }

    [Fact]
    public async Task One_reporter_of_two_spellings_counts_once()
    {
        var target = await TargetAsync();
        var reporters = await ReportersAsync(2);
        await ReportAsync(reporters[0], target.MemberId, target.Name);
        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(target, new { nickname = "rude name" })).StatusCode);

        await ReportAsync(reporters[0], target.MemberId, "rude name");
        await ReportAsync(reporters[1], target.MemberId, "rude name");

        var me = await GetAsync(target, "/api/v1/leaderboard/me");
        Assert.False(me.GetProperty("nameResetPending").GetBoolean());
    }

    [Theory]
    [InlineData("Gro\u1E9E", "Gro\u1E9E")]
    [InlineData("νικος", "ΝΙΚΟΣ")]
    public async Task A_blocked_nickname_with_a_special_capital_stays_blocked(string name, string retry)
    {
        var target = await TargetAsync();
        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(target, new { nickname = name })).StatusCode);
        await ReportThreeTimesAsync(target.MemberId, name);

        var again = await SaveAsync(target, new { nameOption = "nickname", nickname = retry });

        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
    }

    [Fact]
    public async Task A_reported_name_shown_for_an_empty_option_blocks_nothing()
    {
        var target = await TargetAsync("google_name", googleName: null);
        var name = (await GetAsync(target, "/api/v1/leaderboard/me")).GetProperty("displayName").GetString()!;

        await ReportThreeTimesAsync(target.MemberId, name);

        await using var db = Factory.CreateDbContext();
        var member = await db.LeaderboardMembers.IgnoreQueryFilters().SingleAsync(row => row.UserId == target.UserId, Ct);
        Assert.True(member.NameResetPending);
        Assert.False(member.GoogleNameBlocked);
    }

    [Fact]
    public async Task Reported_google_name_disables_the_option()
    {
        var target = await TargetAsync("google_name", googleName: "Rude Google");

        await ReportThreeTimesAsync(target.MemberId, "Rude Google");

        var me = await GetAsync(target, "/api/v1/leaderboard/me");
        Assert.Equal("generated", me.GetProperty("nameOption").GetString());
        Assert.Equal(BlockedByReports, me.GetProperty("googleNameDisabledReason").GetString());
        Assert.Equal("Rude Name", me.GetProperty("nickname").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await SaveAsync(target, new { nameOption = "google_name" })).StatusCode);
    }

    [Fact]
    public async Task Reported_email_disables_the_option()
    {
        var target = await TargetAsync("email");

        await ReportThreeTimesAsync(target.MemberId, target.Email);

        var me = await GetAsync(target, "/api/v1/leaderboard/me");
        Assert.Equal("generated", me.GetProperty("nameOption").GetString());
        Assert.Equal(BlockedByReports, me.GetProperty("emailDisabledReason").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await SaveAsync(target, new { nameOption = "email" })).StatusCode);
    }

    [Fact]
    public async Task Reported_generated_name_is_replaced_without_a_block()
    {
        var target = await TargetAsync("generated");
        var name = (await GetAsync(target, "/api/v1/leaderboard/me")).GetProperty("displayName").GetString()!;

        await ReportThreeTimesAsync(target.MemberId, name);

        var me = await GetAsync(target, "/api/v1/leaderboard/me");
        Assert.NotEqual(name, me.GetProperty("displayName").GetString());
        Assert.Equal("Rude Name", me.GetProperty("nickname").GetString());
        Assert.Equal(JsonValueKind.Null, me.GetProperty("emailDisabledReason").ValueKind);
    }

    [Fact]
    public async Task Two_parallel_third_reports_reset_once()
    {
        var target = await TargetAsync();
        var reporters = await ReportersAsync(4);
        await ReportAsync(reporters[0], target.MemberId, target.Name);
        await ReportAsync(reporters[1], target.MemberId, target.Name);

        var responses = await Task.WhenAll(
            ReportAsync(reporters[2], target.MemberId, target.Name),
            ReportAsync(reporters[3], target.MemberId, target.Name));

        Assert.Equal(
            [HttpStatusCode.NoContent, HttpStatusCode.Conflict],
            responses.Select(response => response.StatusCode).Order());
        await using var db = Factory.CreateDbContext();
        var member = await db.LeaderboardMembers.IgnoreQueryFilters().SingleAsync(row => row.UserId == target.UserId, Ct);
        Assert.Equal(["rude name"], member.BlockedNicknames);
    }

    [Fact]
    public async Task Dismiss_clears_nameResetPending()
    {
        var target = await TargetAsync();
        await ReportThreeTimesAsync(target.MemberId, target.Name);

        var response = await SaveAsync(target, new { dismissNameReset = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await ApiClient.ReadJson(response)).GetProperty("nameResetPending").GetBoolean());
    }
}
