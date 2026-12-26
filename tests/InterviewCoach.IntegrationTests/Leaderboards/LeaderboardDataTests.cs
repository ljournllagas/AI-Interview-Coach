using System.Diagnostics;
using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Leaderboards;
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
                "codingSolutionViews", "leaderboardNameReports", "leaderboardKudosSent", "leaderboardFollows",
                "leaderboardBlocks", "rivalChallenges", "usageLedger"],
            keys.Skip(keys.IndexOf("reviewCompletions")).Take(11));
        Assert.DoesNotContain(other.UserId.ToString(), text);
        Assert.DoesNotContain(other.MemberId.ToString(), text);
        Assert.DoesNotContain(other.Email, text);
    }

    /// <summary>Kudos, a follow and an open Rival Challenge from one user to the other.</summary>
    private async Task SeedSocialAsync(Guid from, Guid to)
    {
        var now = DateTimeOffset.UtcNow;
        await using var db = Factory.CreateDbContextForUser(from);
        db.LeaderboardKudos.Add(new LeaderboardKudos
        {
            UserId = from,
            ReceiverUserId = to,
            CareerProfileKey = Backend,
            WeekStart = LeaderboardRules.WeekStart(now),
            CreatedAt = now,
        });
        db.LeaderboardFollows.Add(new LeaderboardFollow { UserId = from, FollowedUserId = to, CreatedAt = now });
        db.RivalChallenges.Add(new RivalChallenge
        {
            Id = Guid.NewGuid(),
            UserId = from,
            ReceiverUserId = to,
            CareerProfileKey = Backend,
            ChallengeKey = Challenge,
            Status = "open",
            CreatedAt = now,
            ExpiresAt = now.AddDays(7),
        });
        await db.SaveChangesAsync(Ct);
    }

    private async Task BlockAsync(Guid from, Guid to)
    {
        await using var db = Factory.CreateDbContextForUser(from);
        db.LeaderboardBlocks.Add(new LeaderboardBlock
        {
            UserId = from, BlockedUserId = to, CreatedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync(Ct);
    }

    /// <summary>The social rows that <paramref name="from"/> made about <paramref name="to"/>.</summary>
    private async Task<(int Kudos, int Follows, int Blocks, int Challenges)> SocialAsync(Guid from, Guid to)
    {
        await using var db = Factory.CreateDbContext();
        return (
            await db.LeaderboardKudos.IgnoreQueryFilters()
                .CountAsync(row => row.UserId == from && row.ReceiverUserId == to, Ct),
            await db.LeaderboardFollows.IgnoreQueryFilters()
                .CountAsync(row => row.UserId == from && row.FollowedUserId == to, Ct),
            await db.LeaderboardBlocks.IgnoreQueryFilters()
                .CountAsync(row => row.UserId == from && row.BlockedUserId == to, Ct),
            await db.RivalChallenges.IgnoreQueryFilters()
                .CountAsync(row => row.UserId == from && row.ReceiverUserId == to, Ct));
    }

    private static async Task<(JsonElement Root, string Text)> ExportAsync(Viewer viewer)
    {
        var response = await viewer.Client.GetAsync("/api/v1/account/export", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync(Ct);
        return (JsonDocument.Parse(text).RootElement, text);
    }

    private static List<JsonElement> Items(JsonElement export, string key) =>
        export.GetProperty(key).EnumerateArray().ToList();

    private static IEnumerable<string> Names(JsonElement item) =>
        item.EnumerateObject().Select(property => property.Name);

    [Fact]
    public async Task Export_holds_kudos_sent_follows_blocks_and_challenges_without_user_ids()
    {
        var owner = await OwnerAsync();
        var other = await SeedMemberAsync("Other Person");
        var third = await SeedMemberAsync("Third Person");
        await SeedSocialAsync(owner.UserId, other.UserId);
        await SeedSocialAsync(other.UserId, owner.UserId);
        await SeedSocialAsync(third.UserId, owner.UserId);
        await BlockAsync(owner.UserId, third.UserId);

        var (export, text) = await ExportAsync(owner);

        var kudos = Assert.Single(Items(export, "leaderboardKudosSent"));
        Assert.Equal(["careerProfileKey", "weekStart", "createdAt", "name"], Names(kudos));
        Assert.Equal("Other Person", kudos.GetProperty("name").GetString());
        var follow = Assert.Single(Items(export, "leaderboardFollows"));
        Assert.Equal(["createdAt", "name"], Names(follow));
        Assert.Equal("Other Person", follow.GetProperty("name").GetString());
        var block = Assert.Single(Items(export, "leaderboardBlocks"));
        Assert.Equal(["createdAt", "name"], Names(block));
        Assert.Equal("Third Person", block.GetProperty("name").GetString());
        var challenges = Items(export, "rivalChallenges");
        Assert.All(challenges, item => Assert.Equal(
            ["direction", "name", "careerProfileKey", "challengeKey", "status", "createdAt", "expiresAt",
                "resolvedAt"],
            Names(item)));
        Assert.Equal(
            [("received", "Hidden member"), ("received", "Other Person"), ("sent", "Other Person")],
            challenges
                .Select(item => (item.GetProperty("direction").GetString()!, item.GetProperty("name").GetString()!))
                .Order());
        foreach (var member in new[] { other, third })
        {
            Assert.DoesNotContain(member.UserId.ToString(), text);
            Assert.DoesNotContain(member.MemberId.ToString(), text);
            Assert.DoesNotContain(member.Email, text);
        }
    }

    [Fact]
    public async Task Export_does_not_hold_kudos_received()
    {
        var owner = await OwnerAsync();
        var other = await SeedMemberAsync("Other Person");
        await SeedSocialAsync(other.UserId, owner.UserId);

        var (export, _) = await ExportAsync(owner);

        Assert.Empty(Items(export, "leaderboardKudosSent"));
        Assert.Empty(Items(export, "leaderboardFollows"));
        Assert.Empty(Items(export, "leaderboardBlocks"));
    }

    [Fact]
    public async Task Export_names_a_hidden_member()
    {
        var owner = await OwnerAsync();
        var hidden = await SeedMemberAsync("Hidden Person", visible: false);
        await SeedSocialAsync(owner.UserId, hidden.UserId);
        await BlockAsync(owner.UserId, hidden.UserId);

        var (export, text) = await ExportAsync(owner);

        foreach (var key in new[]
            { "leaderboardKudosSent", "leaderboardFollows", "leaderboardBlocks", "rivalChallenges" })
        {
            Assert.Equal("Hidden member", Assert.Single(Items(export, key)).GetProperty("name").GetString());
        }

        Assert.DoesNotContain("Hidden Person", text);
    }

    [Fact]
    public async Task Export_does_not_tell_the_owner_about_a_block()
    {
        var owner = await OwnerAsync();
        var other = await SeedMemberAsync("Other Person");
        await SeedSocialAsync(owner.UserId, other.UserId);
        await BlockAsync(other.UserId, owner.UserId);

        var (export, _) = await ExportAsync(owner);

        // The challenge list reads "Hidden member" too, so a real name here would give the block away.
        foreach (var key in new[] { "leaderboardKudosSent", "rivalChallenges" })
        {
            Assert.Equal("Hidden member", Assert.Single(Items(export, key)).GetProperty("name").GetString());
        }
    }

    [Fact]
    public async Task Export_shows_a_challenge_past_its_time_as_expired()
    {
        var owner = await OwnerAsync();
        var other = await SeedMemberAsync("Other Person");
        await SeedSocialAsync(owner.UserId, other.UserId);
        await using (var db = Factory.CreateDbContext())
        {
            await db.RivalChallenges.IgnoreQueryFilters().Where(row => row.UserId == owner.UserId)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(row => row.CreatedAt, DateTimeOffset.UtcNow.AddDays(-8))
                    .SetProperty(row => row.ExpiresAt, DateTimeOffset.UtcNow.AddDays(-1)), Ct);
        }

        var (export, _) = await ExportAsync(owner);

        Assert.Equal(
            "expired", Assert.Single(Items(export, "rivalChallenges")).GetProperty("status").GetString());
    }

    /// <summary>The "Delete data" statements of scripts/replay-tombstones.mjs.</summary>
    private static async Task<string> ReplaySqlAsync(Guid userId)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, "InterviewCoach.slnx")))
        {
            directory = directory.Parent!;
        }

        var script = new Uri(Path.Combine(directory.FullName, "scripts", "replay-tombstones.mjs")).AbsoluteUri;
        var start = new ProcessStartInfo("node") { RedirectStandardOutput = true };
        foreach (var argument in new[]
        {
            "--input-type=module", "-e",
            $"import {{ buildAllResetSql }} from '{script}'; process.stdout.write(buildAllResetSql(process.argv[1]));",
            userId.ToString(),
        })
        {
            start.ArgumentList.Add(argument);
        }

        using var node = Process.Start(start)!;
        var sql = await node.StandardOutput.ReadToEndAsync(Ct);
        await node.WaitForExitAsync(Ct);
        Assert.Equal(0, node.ExitCode);
        return sql;
    }

    [Fact]
    public async Task The_replay_SQL_of_Delete_data_runs_on_the_schema()
    {
        var user = await SeedMemberAsync("Replayed", points: 10);
        var other = await SeedMemberAsync("Other Person");
        await SeedSocialAsync(user.UserId, other.UserId);
        await SeedSocialAsync(other.UserId, user.UserId);
        await BlockAsync(user.UserId, other.UserId);
        var sql = await ReplaySqlAsync(user.UserId);
        await using var db = Factory.CreateDbContext();
        await db.Database.OpenConnectionAsync(Ct);

        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(Ct);

        Assert.Equal((0, 0, 0, 0), await SocialAsync(user.UserId, other.UserId));
        Assert.Equal((1, 1, 0, 0), await SocialAsync(other.UserId, user.UserId));
    }

    [Fact]
    public async Task Delete_data_removes_own_social_rows_and_keeps_rows_of_others()
    {
        var owner = await OwnerAsync();
        var other = await SeedMemberAsync("Other Person");
        await SeedSocialAsync(owner.UserId, other.UserId);
        await SeedSocialAsync(other.UserId, owner.UserId);
        await BlockAsync(owner.UserId, other.UserId);
        await BlockAsync(other.UserId, owner.UserId);

        await DeleteAsync(owner, "/api/v1/data");

        Assert.Equal((0, 0, 0, 0), await SocialAsync(owner.UserId, other.UserId));
        // Kudos received, follows and blocks of others stay. Challenges go in both directions.
        Assert.Equal((1, 1, 1, 0), await SocialAsync(other.UserId, owner.UserId));
    }

    [Fact]
    public async Task Delete_data_leaves_no_bonus_of_a_completion_in_progress()
    {
        var owner = await OwnerAsync();
        var other = await SeedMemberAsync("Other Person");
        await SeedSocialAsync(owner.UserId, other.UserId);
        await using var holder = Factory.CreateDbContextForUser(owner.UserId);
        await using var hold = await holder.Database.BeginTransactionAsync(Ct);
        // A completion by the other user: it takes the challenge row, then adds the bonus of the sender.
        await holder.Database.ExecuteSqlAsync(
            $"UPDATE rival_challenges SET status = 'completed' WHERE sender_user_id = {owner.UserId}", Ct);
        var now = DateTimeOffset.UtcNow;
        holder.ScoreEvents.Add(new ScoreEvent
        {
            Id = Guid.NewGuid(),
            UserId = owner.UserId,
            CareerProfileKey = Backend,
            Source = ScoreSources.RivalBonus,
            SourceKey = Guid.NewGuid().ToString(),
            Points = 5,
            WeekStart = LeaderboardRules.WeekStart(now),
            EarnedAt = now,
        });
        await holder.SaveChangesAsync(Ct);
        var deletion = DeleteAsync(owner, "/api/v1/data");
        await WaitForBlockedAsync(1);

        await hold.CommitAsync(Ct);
        await deletion;

        Assert.Equal(0, (await CountsAsync(owner.UserId)).Events);
    }

    [Fact]
    public async Task Delete_data_waits_for_the_social_lock()
    {
        var owner = await OwnerAsync();
        await using var holder = Factory.CreateDbContext();
        await using var hold = await holder.Database.BeginTransactionAsync(Ct);
        var lockKey = $"social:{owner.UserId}";
        await holder.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))", Ct);
        var deletion = DeleteAsync(owner, "/api/v1/data");

        await WaitForBlockedAsync(1);

        await hold.CommitAsync(Ct);
        await deletion;
    }

    [Fact]
    public async Task Delete_account_removes_the_user_from_others_lists()
    {
        var owner = await OwnerAsync();
        var other = await SeedMemberAsync("Other Person");
        await SeedSocialAsync(other.UserId, owner.UserId);
        await BlockAsync(other.UserId, owner.UserId);

        await DeleteAsync(owner, "/api/v1/account");

        Assert.Equal((0, 0, 0, 0), await SocialAsync(other.UserId, owner.UserId));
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
    public async Task Visible_member_is_off_leaderboards_after_delete_data_until_they_turn_them_on()
    {
        var owner = await OwnerAsync();
        await DeleteAsync(owner, "/api/v1/data");
        owner = await CompleteOnboardingAsync(owner);

        Assert.False((await GetAsync(owner, "/api/v1/leaderboard/me")).GetProperty("visible").GetBoolean());
        Assert.False((await SavedAsync(owner, new { confirmNotice = true })).GetProperty("visible").GetBoolean());
        Assert.True((await SavedAsync(owner, new { visible = true })).GetProperty("visible").GetBoolean());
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
