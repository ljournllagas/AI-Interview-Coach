using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Leaderboards;
using InterviewCoach.Domain.Leaderboards;
using InterviewCoach.Infrastructure.Leaderboards;
using InterviewCoach.IntegrationTests.Infrastructure;
using InterviewCoach.IntegrationTests.Interviews;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Leaderboards;

[Collection("api")]
public sealed class MembershipTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private const string Me = "/api/v1/leaderboard/me";
    private const string Backend = "dotnet-backend-engineer";
    private const string Ai = "ai-engineer";

    private sealed record Member(HttpClient Client, string Token, string Email, Guid UserId);

    private async Task<Member> SignInAsync(bool completeOnboarding = true)
    {
        var email = $"member-{Guid.NewGuid():N}@example.test";
        var (client, token) = await ApiClient.SignedInAsync(
            Factory.WithConfig(), email: email, completeOnboarding: completeOnboarding);
        await using var db = Factory.CreateDbContext();
        var userId = (await db.Users.SingleAsync(row => row.Email == email, Ct)).Id;
        return new Member(client, token, email, userId);
    }

    private static async Task<JsonElement> ReadAsync(Member member) =>
        await ApiClient.ReadJson(await member.Client.GetAsync(Me, Ct));

    private static Task<HttpResponseMessage> PutAsync(Member member, object body) =>
        ApiClient.SendAsync(member.Client, HttpMethod.Put, Me, member.Token, body);

    private static async Task<JsonElement> SaveAsync(Member member, object body)
    {
        var response = await PutAsync(member, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    private static object Nickname(string nickname) => new { nameOption = "nickname", nickname, confirmNotice = true };

    private static string? Text(JsonElement view, string property) => view.GetProperty(property).GetString();

    private static bool Flag(JsonElement view, string property) => view.GetProperty(property).GetBoolean();

    private async Task<LeaderboardMember?> RowAsync(Guid userId)
    {
        await using var db = Factory.CreateDbContext();
        return await db.LeaderboardMembers.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(row => row.UserId == userId, Ct);
    }

    private async Task SetGoogleNameAsync(Guid userId, string? googleName)
    {
        await using var db = Factory.CreateDbContext();
        await db.Users.Where(row => row.Id == userId)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.GoogleName, googleName), Ct);
    }

    private static async Task SelectProfilesAsync(Member member) =>
        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(
            member.Client,
            HttpMethod.Put,
            "/api/v1/career-profile-selections",
            member.Token,
            new { profileKeys = new[] { Backend, Ai }, primaryProfileKey = Ai })).StatusCode);

    private static JsonElement Profile(JsonElement view, string key) =>
        view.GetProperty("profiles").EnumerateArray().Single(row => row.GetProperty("profileKey").GetString() == key);

    [Fact]
    public async Task New_user_reads_defaults()
    {
        var member = await SignInAsync();

        var view = await ReadAsync(member);

        Assert.False(Flag(view, "noticeSeen"));
        Assert.False(Flag(view, "visible"));
        Assert.Equal("generated", Text(view, "nameOption"));
        Assert.Null(Text(view, "generatedName"));
        Assert.Null(Text(view, "displayName"));
        Assert.Null(Text(view, "nickname"));
        Assert.Equal(member.Email, Text(view, "email"));
        Assert.False(Flag(view, "nameValueMissing"));
        Assert.Null(await RowAsync(member.UserId));
    }

    [Fact]
    public async Task Gate_allows_get_and_put_before_onboarding()
    {
        var member = await SignInAsync(completeOnboarding: false);

        Assert.Equal(HttpStatusCode.OK, (await member.Client.GetAsync(Me, Ct)).StatusCode);
        await SaveAsync(member, new { confirmNotice = true });
    }

    [Fact]
    public async Task Save_without_confirm_is_409_NOTICE_REQUIRED()
    {
        var member = await SignInAsync();

        await AssertProblemAsync(
            await PutAsync(member, new { visible = false }), HttpStatusCode.Conflict, "NOTICE_REQUIRED");
        Assert.Null(await RowAsync(member.UserId));
    }

    [Fact]
    public async Task Confirm_with_the_switch_on_shows_the_member()
    {
        var member = await SignInAsync();

        Assert.True(Flag(await SaveAsync(member, new { visible = true, confirmNotice = true }), "visible"));
        // A later save that does not send the switch keeps it.
        Assert.True(Flag(await SaveAsync(member, Nickname("Still Here")), "visible"));
    }

    [Fact]
    public async Task Confirm_creates_a_hidden_row()
    {
        var member = await SignInAsync();

        var view = await SaveAsync(member, new { confirmNotice = true });

        Assert.True(Flag(view, "noticeSeen"));
        Assert.False(Flag(view, "visible"));
        Assert.Matches(@"^Learner \d{4}$", Text(view, "generatedName"));
        Assert.Equal(Text(view, "generatedName"), Text(view, "displayName"));
        Assert.NotNull((await RowAsync(member.UserId))!.NoticeSeenAt);
    }

    [Fact]
    public async Task Confirm_with_google_name_when_column_is_null_is_400_NAME_INVALID()
    {
        var member = await SignInAsync();
        await SetGoogleNameAsync(member.UserId, null);

        var response = await PutAsync(member, new { nameOption = "google_name", confirmNotice = true });

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "NAME_INVALID");
        Assert.Null(await RowAsync(member.UserId));
        Assert.Equal(
            "Sign out and sign in again to use your Google name.",
            Text(await ReadAsync(member), "googleNameDisabledReason"));
    }

    [Fact]
    public async Task Empty_google_name_shows_generated()
    {
        var member = await SignInAsync();
        await SetGoogleNameAsync(member.UserId, "Ada Lovelace");
        var saved = await SaveAsync(member, new { nameOption = "google_name", confirmNotice = true });
        Assert.Equal("Ada Lovelace", Text(saved, "displayName"));

        await SetGoogleNameAsync(member.UserId, string.Empty);
        var view = await ReadAsync(member);

        Assert.Equal("google_name", Text(view, "nameOption"));
        Assert.Equal(Text(view, "generatedName"), Text(view, "displayName"));
        Assert.True(Flag(view, "nameValueMissing"));
        Assert.Equal("Your Google account has no name to show.", Text(view, "googleNameDisabledReason"));
        // Sending the stored option again does not block the rest of the save.
        Assert.False(Flag(await SaveAsync(member, new { nameOption = "google_name", visible = false }), "visible"));
    }

    [Fact]
    public async Task Blocked_name_options_cannot_be_selected()
    {
        var member = await SignInAsync();
        await SetGoogleNameAsync(member.UserId, "Ada Lovelace");
        await SaveAsync(member, new { confirmNotice = true });
        await using (var db = Factory.CreateDbContextForUser(member.UserId))
        {
            var row = await db.LeaderboardMembers.IgnoreQueryFilters().SingleAsync(r => r.UserId == member.UserId, Ct);
            row.EmailBlocked = true;
            row.GoogleNameBlocked = true;
            row.BlockedNicknames = ["Bad Name"];
            await db.SaveChangesAsync(Ct);
        }

        await AssertProblemAsync(
            await PutAsync(member, new { nameOption = "email" }), HttpStatusCode.BadRequest, "NAME_INVALID");
        await AssertProblemAsync(
            await PutAsync(member, new { nameOption = "google_name" }), HttpStatusCode.BadRequest, "NAME_INVALID");
        await AssertProblemAsync(
            await PutAsync(member, Nickname("bad name")), HttpStatusCode.BadRequest, "NAME_INVALID");

        var view = await ReadAsync(member);
        const string blocked = "Other users reported this name. You cannot select it again.";
        Assert.Equal(blocked, Text(view, "emailDisabledReason"));
        Assert.Equal(blocked, Text(view, "googleNameDisabledReason"));
    }

    [Fact]
    public async Task One_field_save_leaves_the_others()
    {
        var member = await SignInAsync();
        await SelectProfilesAsync(member);
        await SaveAsync(member, new
        {
            nameOption = "nickname",
            nickname = "Kept Name",
            profileVisibility = new Dictionary<string, bool> { [Backend] = false },
            confirmNotice = true,
        });

        var view = await SaveAsync(member, new { visible = false });

        Assert.False(Flag(view, "visible"));
        Assert.Equal("nickname", Text(view, "nameOption"));
        Assert.Equal("Kept Name", Text(view, "nickname"));
        Assert.False(Flag(Profile(view, Backend), "visible"));
        Assert.True(Flag(Profile(view, Ai), "visible"));
    }

    [Fact]
    public async Task Profiles_show_points_and_tier()
    {
        var member = await SignInAsync();
        await SelectProfilesAsync(member);
        await using (var db = Factory.CreateDbContextForUser(member.UserId))
        {
            var now = DateTimeOffset.UtcNow;
            for (var index = 0; index < 9; index++)
            {
                var earnedAt = index < 2 ? now : now.AddDays(-14);
                db.ScoreEvents.Add(new ScoreEvent
                {
                    Id = Guid.NewGuid(),
                    UserId = member.UserId,
                    CareerProfileKey = Backend,
                    Source = ScoreSources.CodingPass,
                    SourceKey = $"challenge-{index}",
                    Points = LeaderboardRules.CodingPassPoints,
                    WeekStart = LeaderboardRules.WeekStart(earnedAt),
                    EarnedAt = earnedAt,
                });
            }

            await db.SaveChangesAsync(Ct);
        }

        var view = await ReadAsync(member);

        Assert.Equal(2, view.GetProperty("profiles").GetArrayLength());
        var backend = Profile(view, Backend);
        Assert.Equal(20, backend.GetProperty("weekPoints").GetInt32());
        Assert.Equal(90, backend.GetProperty("allPoints").GetInt32());
        Assert.Equal("Silver", Text(backend, "tier"));
        Assert.Equal(0, Profile(view, Ai).GetProperty("allPoints").GetInt32());
        Assert.Equal("Bronze", Text(Profile(view, Ai), "tier"));
    }

    [Fact]
    public async Task Nickname_taken_in_other_case_is_409_NAME_TAKEN()
    {
        var first = await SignInAsync();
        var second = await SignInAsync();
        await SaveAsync(first, Nickname("Ada Lovelace"));

        var response = await PutAsync(second, Nickname("ADA LOVELACE"));

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "NAME_TAKEN");
        Assert.Null(await RowAsync(second.UserId));
    }

    [Fact]
    public async Task Fourth_change_in_7_days_is_429()
    {
        var member = await SignInAsync();
        await SaveAsync(member, new { confirmNotice = true });
        foreach (var name in new[] { "Limit One", "Limit Two", "Limit Three" })
        {
            await SaveAsync(member, Nickname(name));
        }

        await AssertProblemAsync(
            await PutAsync(member, Nickname("Limit Four")), HttpStatusCode.TooManyRequests, "NAME_CHANGE_LIMIT");
        Assert.Equal("Limit Three", (await RowAsync(member.UserId))!.Nickname);
        // A save that changes no name does not count.
        await SaveAsync(member, Nickname("Limit Three"));
        await SaveAsync(member, new { visible = false });

        await using (var db = Factory.CreateDbContextForUser(member.UserId))
        {
            var row = await db.LeaderboardMembers.IgnoreQueryFilters().SingleAsync(r => r.UserId == member.UserId, Ct);
            row.NameChangeWindowStart = row.NameChangeWindowStart!.Value.AddDays(-7);
            await db.SaveChangesAsync(Ct);
        }

        await SaveAsync(member, Nickname("Limit Four"));
    }

    [Fact]
    public async Task Repeated_confirmNotice_cannot_pass_the_limit()
    {
        var member = await SignInAsync();
        // The save that confirms the notice does not count.
        foreach (var name in new[] { "Repeat Zero", "Repeat One", "Repeat Two", "Repeat Three" })
        {
            await SaveAsync(member, Nickname(name));
        }

        await AssertProblemAsync(
            await PutAsync(member, Nickname("Repeat Four")), HttpStatusCode.TooManyRequests, "NAME_CHANGE_LIMIT");
    }

    [Fact]
    public async Task Parallel_saves_cannot_pass_the_limit()
    {
        var member = await SignInAsync();

        var confirms = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => PutAsync(member, new { confirmNotice = true })));
        var changes = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(index => PutAsync(member, Nickname($"Parallel {index}x"))));

        Assert.All(confirms, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Equal(3, changes.Count(response => response.StatusCode == HttpStatusCode.OK));
        Assert.Equal(5, changes.Count(response => response.StatusCode == HttpStatusCode.TooManyRequests));
    }

    [Fact]
    public async Task Generated_name_is_locked_until_the_transaction_ends()
    {
        await using var first = Factory.CreateDbContext();
        await using var second = Factory.CreateDbContext();
        await using var transaction = await first.Database.BeginTransactionAsync(Ct);
        await new LeaderboardMemberService(first, new LeaderboardReadService(first, TimeProvider.System), TimeProvider.System).NewGeneratedNameAsync(Ct);

        var free = await second.Database
            .SqlQuery<bool>($"SELECT pg_try_advisory_xact_lock(hashtextextended('leaderboard-generated-name', 0)) AS \"Value\"")
            .SingleAsync(Ct);

        Assert.False(free);
    }

    [Fact]
    public async Task Unknown_profile_key_is_404()
    {
        var member = await SignInAsync();

        var response = await PutAsync(member, new
        {
            profileVisibility = new Dictionary<string, bool> { ["no-such-profile"] = false },
            confirmNotice = true,
        });

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "CAREER_PROFILE_NOT_FOUND");
        Assert.Null(await RowAsync(member.UserId));
    }

    [Fact]
    public async Task Two_users_read_only_their_own_row()
    {
        var first = await SignInAsync();
        var second = await SignInAsync();
        await SaveAsync(first, new { nameOption = "nickname", nickname = "Only Mine", visible = false, confirmNotice = true });

        var view = await ReadAsync(second);

        Assert.False(Flag(view, "noticeSeen"));
        Assert.False(Flag(view, "visible"));
        Assert.Null(Text(view, "nickname"));
        Assert.Equal(second.Email, Text(view, "email"));
    }

    [Fact]
    public async Task Response_has_no_user_id_and_is_no_store()
    {
        var member = await SignInAsync();
        var saved = await PutAsync(member, new { confirmNotice = true });
        var read = await member.Client.GetAsync(Me, Ct);

        foreach (var response in new[] { saved, read })
        {
            Assert.True(response.Headers.CacheControl!.NoStore);
            var body = await response.Content.ReadAsStringAsync(Ct);
            Assert.DoesNotContain("userId", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(member.UserId.ToString(), body, StringComparison.OrdinalIgnoreCase);
        }
    }
}
