using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Coding;
using InterviewCoach.Domain.Leaderboards;
using InterviewCoach.Infrastructure.Leaderboards;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Leaderboards;

[Collection("api")]
public sealed class LeaderboardDataTests(ApiFactory factory) : LeaderboardTestData(factory)
{
    private const string Challenge = "keyset-page-filter";

    private sealed class PassingRunner : ICodeExecutionRunner
    {
        public Task<CodeExecutionResult> RunAsync(CodeExecutionRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(new CodeExecutionResult(CodeExecutionStatus.Passed, 4, 4, [], null, null, false));
    }

    /// <summary>A signed-in member on a host with a coding runner and in-memory storage.</summary>
    private async Task<Viewer> OwnerAsync(bool visible = true, string? hiddenProfile = null)
    {
        var email = $"owner-{Guid.NewGuid():N}@example.test";
        var (client, token) = await ApiClient.SignedInAsync(
            Factory.WithCodingRunner(new PassingRunner()), email: email, googleName: "Owner Google");
        await using var db = Factory.CreateDbContext();
        var userId = (await db.Users.SingleAsync(row => row.Email == email, Ct)).Id;
        var owner = new Viewer(client, token, userId, Guid.NewGuid(), "Owner Nick", email);
        await JoinAsync(
            new Seeded(userId, owner.MemberId, owner.Name, email), visible: visible, hiddenProfile: hiddenProfile);
        return owner;
    }

    /// <summary>Data deletion reopens onboarding; signs in again with it completed.</summary>
    private static async Task<Viewer> CompleteOnboardingAsync(Viewer viewer)
    {
        using var login = new HttpRequestMessage(HttpMethod.Get, "/auth/login");
        login.Headers.Add("X-Test-Email", viewer.Email);
        login.Headers.Add("X-Test-Google-Name", "Owner Google");
        login.Headers.Add("X-Test-Skip-Onboarding", "true");
        await viewer.Client.SendAsync(login, Ct);
        var token = (await GetAsync(viewer, "/api/v1/bootstrap")).GetProperty("csrfToken").GetString()!;
        return viewer with { Token = token };
    }

    private static async Task<JsonElement> PassAsync(Viewer viewer)
    {
        var response = await ApiClient.SendAsync(
            viewer.Client, HttpMethod.Post, "/api/v1/coding-attempts", viewer.Token,
            new { challengeKey = Challenge, code = "x = 1" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ApiClient.ReadJson(response)).GetProperty("signalPoints");
    }

    private static async Task DeleteAsync(Viewer viewer, string path)
    {
        var response = await ApiClient.SendAsync(
            viewer.Client, HttpMethod.Delete, path, viewer.Token, new { confirm = "DELETE" });
        Assert.True(response.IsSuccessStatusCode, response.StatusCode.ToString());
    }

    private static Task<HttpResponseMessage> SaveAsync(Viewer viewer, object body) =>
        ApiClient.SendAsync(viewer.Client, HttpMethod.Put, "/api/v1/leaderboard/me", viewer.Token, body);

    private static async Task<JsonElement> SavedAsync(Viewer viewer, object body)
    {
        var response = await SaveAsync(viewer, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private async Task AddReportAsync(Guid reporterId, Guid reportedId, string name)
    {
        await using var db = Factory.CreateDbContextForUser(reporterId);
        db.LeaderboardNameReports.Add(new LeaderboardNameReport
        {
            UserId = reporterId,
            ReportedUserId = reportedId,
            ReportedName = name,
            CreatedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync(Ct);
    }

    private async Task AddViewAsync(Guid userId, string challengeKey)
    {
        await using var db = Factory.CreateDbContextForUser(userId);
        db.CodingSolutionOpens.Add(new CodingSolutionOpen
        {
            UserId = userId,
            CareerProfileKey = Backend,
            ChallengeKey = challengeKey,
            FirstViewedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync(Ct);
    }

    private async Task<(int Events, int Views, int Members, int Switches, int ReportsMade, int ReportsAbout)> CountsAsync(
        Guid userId)
    {
        await using var db = Factory.CreateDbContext();
        return (
            await db.ScoreEvents.IgnoreQueryFilters().CountAsync(row => row.UserId == userId, Ct),
            await db.CodingSolutionOpens.IgnoreQueryFilters().CountAsync(row => row.UserId == userId, Ct),
            await db.LeaderboardMembers.IgnoreQueryFilters().CountAsync(row => row.UserId == userId, Ct),
            await db.LeaderboardProfileVisibility.IgnoreQueryFilters().CountAsync(row => row.UserId == userId, Ct),
            await db.LeaderboardNameReports.IgnoreQueryFilters().CountAsync(row => row.UserId == userId, Ct),
            await db.LeaderboardNameReports.IgnoreQueryFilters().CountAsync(row => row.ReportedUserId == userId, Ct));
    }

    private async Task<LeaderboardMember> MemberAsync(Guid userId)
    {
        await using var db = Factory.CreateDbContext();
        return await db.LeaderboardMembers.IgnoreQueryFilters().AsNoTracking().SingleAsync(row => row.UserId == userId, Ct);
    }

    [Fact]
    public async Task Export_contains_the_new_keys_for_this_user_only()
    {
        var owner = await OwnerAsync(hiddenProfile: Ai);
        var other = await SeedMemberAsync("Other Person", points: 10);
        await PassAsync(owner);
        await AddReportAsync(owner.UserId, other.UserId, "Other Person");
        await AddReportAsync(other.UserId, owner.UserId, "Owner Nick");
        await AddViewAsync(owner.UserId, "own-challenge");
        await AddViewAsync(other.UserId, "other-challenge");
        await using (var db = Factory.CreateDbContext())
        {
            await db.LeaderboardMembers.IgnoreQueryFilters().Where(row => row.UserId == owner.UserId)
                .ExecuteUpdateAsync(set => set.SetProperty(
                    row => row.BlockedNicknames, new List<string> { "old name" }), Ct);
        }

        var response = await owner.Client.GetAsync("/api/v1/account/export", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync(Ct);
        var export = JsonDocument.Parse(text).RootElement;
        Assert.Equal("Owner Google", export.GetProperty("account").GetProperty("googleName").GetString());
        var member = export.GetProperty("leaderboardMember");
        Assert.Equal("Owner Nick", member.GetProperty("nickname").GetString());
        Assert.Equal("old name", Assert.Single(member.GetProperty("blockedNicknames").EnumerateArray()).GetString());
        Assert.False(member.GetProperty("googleNameBlocked").GetBoolean());
        Assert.False(member.GetProperty("emailBlocked").GetBoolean());
        Assert.False(Assert.Single(export.GetProperty("leaderboardProfileVisibility").EnumerateArray())
            .GetProperty("visible").GetBoolean());
        Assert.Equal(10, Assert.Single(export.GetProperty("scoreEvents").EnumerateArray())
            .GetProperty("points").GetInt32());
        Assert.Equal("own-challenge", Assert.Single(export.GetProperty("codingSolutionViews").EnumerateArray())
            .GetProperty("challengeKey").GetString());
        var report = Assert.Single(export.GetProperty("leaderboardNameReports").EnumerateArray());
        Assert.Equal(["reportedName", "createdAt"], report.EnumerateObject().Select(property => property.Name));
        Assert.Equal("Other Person", report.GetProperty("reportedName").GetString());
        var keys = export.EnumerateObject().Select(property => property.Name).ToList();
        Assert.Equal(
            ["reviewCompletions", "leaderboardMember", "leaderboardProfileVisibility", "scoreEvents",
                "codingSolutionViews", "leaderboardNameReports", "usageLedger"],
            keys.Skip(keys.IndexOf("reviewCompletions")).Take(7));
        Assert.DoesNotContain(other.UserId.ToString(), text);
        Assert.DoesNotContain(other.MemberId.ToString(), text);
        Assert.DoesNotContain(other.Email, text);
    }

    [Fact]
    public async Task Delete_data_removes_points_and_reports_made()
    {
        var owner = await OwnerAsync(hiddenProfile: Ai);
        var other = await SeedMemberAsync("Other Person", points: 10);
        await PassAsync(owner);
        await AddReportAsync(owner.UserId, other.UserId, "Other Person");
        await AddReportAsync(other.UserId, owner.UserId, "Owner Nick");

        await DeleteAsync(owner, "/api/v1/data");

        Assert.Equal((0, 1, 1, 1, 0, 1), await CountsAsync(owner.UserId));
        Assert.Equal(1, (await CountsAsync(other.UserId)).Events);
        await using var db = Factory.CreateDbContext();
        Assert.Equal("Owner Google", (await db.Users.SingleAsync(row => row.Id == owner.UserId, Ct)).GoogleName);
    }

    [Fact]
    public async Task Delete_data_keeps_views_and_passed_challenge_earns_0()
    {
        var owner = await OwnerAsync();
        Assert.Equal(10, (await PassAsync(owner)).GetProperty("earned").GetInt32());
        await DeleteAsync(owner, "/api/v1/data");
        owner = await CompleteOnboardingAsync(owner);

        var again = await PassAsync(owner);

        Assert.Equal(0, again.GetProperty("earned").GetInt32());
        Assert.Equal("solution_opened", again.GetProperty("reason").GetString());
    }

    private async Task WaitForBlockedAsync(int count)
    {
        await using var db = Factory.CreateDbContext();
        for (var attempt = 0; attempt < 200; attempt++)
        {
            var blocked = await db.Database.SqlQuery<int>(
                $"""
                SELECT count(*)::int AS "Value" FROM pg_stat_activity
                WHERE datname = current_database() AND wait_event_type = 'Lock'
                """).SingleAsync(Ct);
            if (blocked >= count)
            {
                return;
            }

            await Task.Delay(50, Ct);
        }

        Assert.Fail($"Fewer than {count} database sessions are waiting for a lock.");
    }

    [Fact]
    public async Task A_pass_submitted_during_delete_data_earns_0()
    {
        var owner = await OwnerAsync();
        Assert.Equal(10, (await PassAsync(owner)).GetProperty("earned").GetInt32());
        await using var holder = Factory.CreateDbContext();
        await using var hold = await holder.Database.BeginTransactionAsync(Ct);
        // Stops the deletion after it wrote the views and removed the points, before it commits.
        await holder.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM leaderboard_members WHERE user_id = {owner.UserId} FOR UPDATE", Ct);
        var deletion = DeleteAsync(owner, "/api/v1/data");
        await WaitForBlockedAsync(1);
        var submission = PassAsync(owner);
        await WaitForBlockedAsync(2);

        await hold.CommitAsync(Ct);
        await deletion;
        var points = await submission;

        Assert.Equal(0, points.GetProperty("earned").GetInt32());
        Assert.Equal(0, (await CountsAsync(owner.UserId)).Events);
    }

    [Fact]
    public async Task A_pass_that_waits_for_the_lock_reads_its_time_after_the_wait()
    {
        var owner = await OwnerAsync();
        await using var holder = Factory.CreateDbContext();
        await using var hold = await holder.Database.BeginTransactionAsync(Ct);
        await ScoreEventWriter.LockAsync(holder, owner.UserId, Ct);
        var submission = PassAsync(owner);
        await WaitForBlockedAsync(1);
        // Delete data adds its view while the submission waits.
        await AddViewAsync(owner.UserId, Challenge);

        await hold.CommitAsync(Ct);

        Assert.Equal(0, (await submission).GetProperty("earned").GetInt32());
    }

    [Fact]
    public async Task Delete_data_resets_member()
    {
        var owner = await OwnerAsync(visible: false);
        var before = await MemberAsync(owner.UserId);
        await using (var db = Factory.CreateDbContext())
        {
            await db.LeaderboardMembers.IgnoreQueryFilters().Where(row => row.UserId == owner.UserId)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(row => row.NameChangeCount, 3)
                    .SetProperty(row => row.NameChangeWindowStart, DateTimeOffset.UtcNow)
                    .SetProperty(row => row.NameResetPending, true)
                    .SetProperty(row => row.GoogleNameBlocked, true)
                    .SetProperty(row => row.EmailBlocked, true)
                    .SetProperty(row => row.BlockedNicknames, new List<string> { "old name" }), Ct);
        }

        await DeleteAsync(owner, "/api/v1/data");

        var member = await MemberAsync(owner.UserId);
        Assert.Equal(
            ("generated", (string?)null, (DateTimeOffset?)null, 0, false, (DateTimeOffset?)null),
            (member.NameOption, member.Nickname, member.NoticeSeenAt, member.NameChangeCount,
                member.NameResetPending, member.NameChangeWindowStart));
        Assert.NotEqual(before.GeneratedName, member.GeneratedName);
        Assert.Equal(before.PublicId, member.PublicId);
        Assert.False(member.Visible);
        Assert.True(member.GoogleNameBlocked);
        Assert.True(member.EmailBlocked);
        Assert.Equal(["old name"], member.BlockedNicknames);
    }

    [Fact]
    public async Task Hidden_member_stays_hidden_after_delete_data_and_confirm()
    {
        var owner = await OwnerAsync(visible: false, hiddenProfile: Backend);
        await DeleteAsync(owner, "/api/v1/data");
        owner = await CompleteOnboardingAsync(owner);
        // Data deletion also removes the profile selection.
        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(
            owner.Client, HttpMethod.Put, "/api/v1/career-profile-selections", owner.Token,
            new { profileKeys = new[] { Backend }, primaryProfileKey = Backend })).StatusCode);

        var me = await SavedAsync(owner, new { confirmNotice = true });

        Assert.False(me.GetProperty("visible").GetBoolean());
        Assert.False(Assert.Single(me.GetProperty("profiles").EnumerateArray()).GetProperty("visible").GetBoolean());
    }

    [Fact]
    public async Task After_3_changes_and_delete_data_a_nickname_confirm_succeeds_and_3_changes_remain()
    {
        var owner = await OwnerAsync();
        foreach (var name in new[] { "First Name", "Second Name", "Third Name" })
        {
            await SavedAsync(owner, new { nickname = name });
        }

        await DeleteAsync(owner, "/api/v1/data");
        owner = await CompleteOnboardingAsync(owner);

        await SavedAsync(owner, new { confirmNotice = true, nameOption = "nickname", nickname = "Fresh Name" });
        foreach (var name in new[] { "First Name", "Second Name", "Third Name" })
        {
            await SavedAsync(owner, new { nickname = name });
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await SaveAsync(owner, new { nickname = "Fourth Name" })).StatusCode);
    }

    [Fact]
    public async Task Delete_account_removes_rows_in_all_five_tables()
    {
        var owner = await OwnerAsync(hiddenProfile: Ai);
        var other = await SeedMemberAsync("Other Person", points: 10);
        await PassAsync(owner);
        await AddViewAsync(owner.UserId, "another-challenge");

        await AddReportAsync(owner.UserId, other.UserId, "Other Person");
        await AddReportAsync(other.UserId, owner.UserId, "Owner Nick");

        await DeleteAsync(owner, "/api/v1/account");

        Assert.Equal((0, 0, 0, 0, 0, 0), await CountsAsync(owner.UserId));
        Assert.Equal(1, (await CountsAsync(other.UserId)).Members);
    }

    [Fact]
    public async Task Name_block_survives_delete_data()
    {
        var owner = await OwnerAsync();
        await using (var db = Factory.CreateDbContext())
        {
            await db.LeaderboardMembers.IgnoreQueryFilters().Where(row => row.UserId == owner.UserId)
                .ExecuteUpdateAsync(set => set.SetProperty(
                    row => row.BlockedNicknames, new List<string> { "rude name" }), Ct);
        }

        await DeleteAsync(owner, "/api/v1/data");
        owner = await CompleteOnboardingAsync(owner);
        var response = await SaveAsync(owner, new { confirmNotice = true, nameOption = "nickname", nickname = "Rude Name" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("NAME_INVALID", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Interview_replay_removes_points()
    {
        var user = await SeedUserAsync("Replayed");
        await SeedScoreAsync(user.UserId, 80, level: "mid");
        await using var db = Factory.CreateDbContext();
        var interviewId = (await db.ScoreEvents.IgnoreQueryFilters().SingleAsync(row => row.UserId == user.UserId, Ct))
            .InterviewId!.Value;

        // The statement of the interview replay in scripts/replay-tombstones.mjs.
        await db.Database.ExecuteSqlAsync(
            $"DELETE FROM interviews WHERE id = {interviewId} AND user_id = {user.UserId}", Ct);

        Assert.Equal(0, (await CountsAsync(user.UserId)).Events);
    }
}
