using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.Leaderboards;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Leaderboards;

[Collection("api")]
public sealed class SocialTests(ApiFactory factory) : LeaderboardTestData(factory)
{
    [Fact]
    public async Task A_user_without_a_member_row_can_follow_and_block()
    {
        var viewer = await SignInAsync();
        var member = await SeedMemberAsync("Ada");

        await AssertNoContentAsync(viewer, HttpMethod.Put, member.MemberId, "follow");
        Assert.Single(await ListAsync(viewer, "following"));
        await AssertNoContentAsync(viewer, HttpMethod.Put, member.MemberId, "block");
        Assert.Single(await ListAsync(viewer, "blocked"));
    }

    [Fact]
    public async Task Follow_then_read_me_lists_the_member()
    {
        var viewer = await SignInMemberAsync();
        var member = await SeedMemberAsync("Ada");

        await AssertNoContentAsync(viewer, HttpMethod.Put, member.MemberId, "follow");
        await AssertNoContentAsync(viewer, HttpMethod.Put, member.MemberId, "follow");

        var followed = Assert.Single(await ListAsync(viewer, "following"));
        Assert.Equal(member.MemberId, followed.GetProperty("memberId").GetGuid());
        Assert.Equal("Ada", followed.GetProperty("name").GetString());
    }

    [Fact]
    public async Task Followed_member_sees_nothing()
    {
        var viewer = await SignInMemberAsync();
        var other = await SignInMemberAsync(name: "Other");

        await AssertNoContentAsync(viewer, HttpMethod.Put, other.MemberId, "follow");

        Assert.Empty(await ListAsync(other, "following"));
        Assert.Empty(await ListAsync(other, "blocked"));
    }

    [Theory]
    [InlineData("follow")]
    [InlineData("block")]
    public async Task Own_member_returns_400(string action)
    {
        var viewer = await SignInMemberAsync();

        await AssertProblemAsync(
            await SendAsync(viewer, HttpMethod.Put, Path(viewer.MemberId, action)),
            HttpStatusCode.BadRequest, "CANNOT_TARGET_SELF");

        Assert.Empty(await ListAsync(viewer, "blocked"));
    }

    [Fact]
    public async Task Follow_of_hidden_or_unknown_member_returns_404()
    {
        var viewer = await SignInMemberAsync();
        var hidden = await SeedMemberAsync("Gone", visible: false);
        var hiddenProfile = await SeedMemberAsync("Switched Off", hiddenProfile: Backend);

        foreach (var memberId in new[] { hidden.MemberId, hiddenProfile.MemberId, Guid.NewGuid() })
        {
            await AssertProblemAsync(
                await SendAsync(viewer, HttpMethod.Put, Path(memberId, "follow")),
                HttpStatusCode.NotFound, "MEMBER_NOT_FOUND");
        }
    }

    [Fact]
    public async Task Block_of_unknown_member_returns_404()
    {
        var viewer = await SignInMemberAsync();

        await AssertProblemAsync(
            await SendAsync(viewer, HttpMethod.Put, Path(Guid.NewGuid(), "block")),
            HttpStatusCode.NotFound, "MEMBER_NOT_FOUND");
    }

    [Fact]
    public async Task The_100th_follow_succeeds_and_the_101st_returns_409()
    {
        var viewer = await SignInMemberAsync();
        var member = await SeedMemberAsync("Ada");
        var extra = await SeedMemberAsync("Extra");
        await using (var db = Factory.CreateDbContext())
        {
            var suffix = Guid.NewGuid().ToString("N");
            await db.Database.ExecuteSqlAsync(
                $"""
                WITH added AS (
                  INSERT INTO users (id, email, created_at, updated_at)
                  SELECT gen_random_uuid(), 'f' || n || '-' || {suffix} || '@example.test', now(), now()
                  FROM generate_series(1, 99) n
                  RETURNING id)
                INSERT INTO leaderboard_follows (follower_user_id, followed_user_id, created_at)
                SELECT {viewer.UserId}, id, now() FROM added
                """, Ct);
        }

        await AssertNoContentAsync(viewer, HttpMethod.Put, member.MemberId, "follow");

        await AssertProblemAsync(
            await SendAsync(viewer, HttpMethod.Put, Path(extra.MemberId, "follow")),
            HttpStatusCode.Conflict, "FOLLOW_LIMIT");
    }

    [Fact]
    public async Task Block_removes_follows_in_both_directions_and_expires_open_challenges()
    {
        var viewer = await SignInMemberAsync();
        var other = await SignInMemberAsync(name: "Other");
        var third = await SeedMemberAsync("Third");
        await AssertNoContentAsync(viewer, HttpMethod.Put, other.MemberId, "follow");
        await AssertNoContentAsync(other, HttpMethod.Put, viewer.MemberId, "follow");
        await AssertNoContentAsync(viewer, HttpMethod.Put, third.MemberId, "follow");
        await AddChallengeAsync(viewer.UserId, other.UserId);
        await AddChallengeAsync(other.UserId, viewer.UserId);
        await AddChallengeAsync(viewer.UserId, third.UserId);

        await AssertNoContentAsync(viewer, HttpMethod.Put, other.MemberId, "block");
        await AssertNoContentAsync(viewer, HttpMethod.Put, other.MemberId, "block");

        Assert.Equal("Third", Assert.Single(await ListAsync(viewer, "following")).GetProperty("name").GetString());
        Assert.Empty(await ListAsync(other, "following"));
        Assert.Equal(other.MemberId, Assert.Single(await ListAsync(viewer, "blocked")).GetProperty("memberId").GetGuid());
        Assert.Empty(await ListAsync(other, "blocked"));
        await using var db = Factory.CreateDbContext();
        var challenges = await db.RivalChallenges.IgnoreQueryFilters().AsNoTracking().ToListAsync(Ct);
        Assert.Equal(
            ["open"],
            challenges.Where(row => row.ReceiverUserId == third.UserId).Select(row => row.Status));
        Assert.All(
            challenges.Where(row => row.ReceiverUserId != third.UserId),
            row => Assert.Equal(("expired", true), (row.Status, row.ResolvedAt is not null)));
    }

    [Fact]
    public async Task Blocked_member_cannot_follow_the_blocker()
    {
        var viewer = await SignInMemberAsync();
        var other = await SignInMemberAsync(name: "Other");
        await AssertNoContentAsync(viewer, HttpMethod.Put, other.MemberId, "block");

        await AssertProblemAsync(
            await SendAsync(other, HttpMethod.Put, Path(viewer.MemberId, "follow")),
            HttpStatusCode.NotFound, "MEMBER_NOT_FOUND");
        await AssertProblemAsync(
            await SendAsync(viewer, HttpMethod.Put, Path(other.MemberId, "follow")),
            HttpStatusCode.NotFound, "MEMBER_NOT_FOUND");
    }

    [Fact]
    public async Task Unblock_and_unfollow_of_a_hidden_member_return_204_and_remove_the_row()
    {
        var viewer = await SignInMemberAsync();
        var followed = await SeedMemberAsync("Followed");
        var blocked = await SeedMemberAsync("Blocked");
        await AssertNoContentAsync(viewer, HttpMethod.Put, followed.MemberId, "follow");
        await AssertNoContentAsync(viewer, HttpMethod.Put, blocked.MemberId, "block");
        await HideAsync(followed.UserId);
        await HideAsync(blocked.UserId);

        Assert.Equal("Hidden member", Assert.Single(await ListAsync(viewer, "following")).GetProperty("name").GetString());
        Assert.Equal("Hidden member", Assert.Single(await ListAsync(viewer, "blocked")).GetProperty("name").GetString());

        await AssertNoContentAsync(viewer, HttpMethod.Delete, followed.MemberId, "follow");
        await AssertNoContentAsync(viewer, HttpMethod.Delete, blocked.MemberId, "block");
        await AssertNoContentAsync(viewer, HttpMethod.Delete, blocked.MemberId, "block");

        Assert.Empty(await ListAsync(viewer, "following"));
        Assert.Empty(await ListAsync(viewer, "blocked"));
    }

    [Fact]
    public async Task Unblock_and_unfollow_by_another_user_leave_the_rows()
    {
        var viewer = await SignInMemberAsync();
        var other = await SignInMemberAsync(name: "Other");
        var followed = await SeedMemberAsync("Followed");
        var blocked = await SeedMemberAsync("Blocked");
        await AssertNoContentAsync(viewer, HttpMethod.Put, followed.MemberId, "follow");
        await AssertNoContentAsync(viewer, HttpMethod.Put, blocked.MemberId, "block");

        await AssertNoContentAsync(other, HttpMethod.Delete, followed.MemberId, "follow");
        await AssertNoContentAsync(other, HttpMethod.Delete, blocked.MemberId, "block");

        Assert.Equal("Followed", Assert.Single(await ListAsync(viewer, "following")).GetProperty("name").GetString());
        Assert.Equal("Blocked", Assert.Single(await ListAsync(viewer, "blocked")).GetProperty("name").GetString());
    }

    [Fact]
    public async Task Block_of_a_hidden_member_returns_204_and_lists_it()
    {
        var viewer = await SignInMemberAsync();
        var hidden = await SeedMemberAsync("Gone", visible: false);

        await AssertNoContentAsync(viewer, HttpMethod.Put, hidden.MemberId, "block");

        Assert.Equal(hidden.MemberId, Assert.Single(await ListAsync(viewer, "blocked")).GetProperty("memberId").GetGuid());
    }

    [Theory]
    [InlineData("switched_off")]
    [InlineData("deselected")]
    [InlineData("unconfirmed")]
    [InlineData("no_member_row")]
    public async Task Listed_member_that_no_profile_shows_has_no_name(string cause)
    {
        var viewer = await SignInMemberAsync();
        var member = await SeedMemberAsync("Ada");
        await AssertNoContentAsync(viewer, HttpMethod.Put, member.MemberId, "follow");

        await using (var db = Factory.CreateDbContext())
        {
            await (cause switch
            {
                "switched_off" => db.Database.ExecuteSqlAsync(
                    $"""
                    INSERT INTO leaderboard_profile_visibility (user_id, career_profile_key, visible)
                    VALUES ({member.UserId}, {Backend}, FALSE)
                    """, Ct),
                "deselected" => db.Database.ExecuteSqlAsync(
                    $"DELETE FROM user_career_profiles WHERE user_id = {member.UserId}", Ct),
                "unconfirmed" => db.Database.ExecuteSqlAsync(
                    $"UPDATE leaderboard_members SET notice_seen_at = NULL WHERE user_id = {member.UserId}", Ct),
                _ => db.Database.ExecuteSqlAsync(
                    $"DELETE FROM leaderboard_members WHERE user_id = {member.UserId}", Ct),
            });
        }

        var listed = Assert.Single(await ListAsync(viewer, "following"));
        Assert.Equal("Hidden member", listed.GetProperty("name").GetString());
        Assert.Equal(
            cause == "no_member_row" ? Guid.Empty : member.MemberId, listed.GetProperty("memberId").GetGuid());
    }

    [Theory]
    [InlineData("nickname")]
    [InlineData("google_name")]
    [InlineData("email")]
    public async Task Listed_member_shows_only_the_chosen_name(string option)
    {
        var viewer = await SignInMemberAsync();
        var member = await SeedUserAsync("Nick Chosen", googleName: "Grace Google");
        await JoinAsync(member, nameOption: option);
        await AssertNoContentAsync(viewer, HttpMethod.Put, member.MemberId, "follow");

        var me = await GetAsync(viewer, "/api/v1/leaderboard/me");

        var chosen = option switch { "google_name" => "Grace Google", "email" => member.Email, _ => member.Name };
        var listed = Assert.Single(me.GetProperty("following").EnumerateArray().ToList());
        Assert.Equal(chosen, listed.GetProperty("name").GetString());
        foreach (var other in new[] { "Grace Google", member.Email, member.Name }.Where(name => name != chosen))
        {
            Assert.DoesNotContain(other, me.GetRawText());
        }
    }

    [Fact]
    public async Task Me_response_holds_no_user_id_and_no_email()
    {
        var viewer = await SignInMemberAsync();
        var followed = await SeedMemberAsync("Followed");
        var blocked = await SeedMemberAsync("Blocked");
        await AssertNoContentAsync(viewer, HttpMethod.Put, followed.MemberId, "follow");
        await AssertNoContentAsync(viewer, HttpMethod.Put, blocked.MemberId, "block");

        var text = (await GetAsync(viewer, "/api/v1/leaderboard/me")).GetRawText();

        foreach (var other in new[] { followed, blocked })
        {
            Assert.DoesNotContain(other.UserId.ToString(), text);
            Assert.DoesNotContain(other.Email, text);
        }
    }

    [Theory]
    [InlineData("follow")]
    [InlineData("block")]
    public async Task Write_without_antiforgery_token_returns_400(string action)
    {
        var viewer = await SignInMemberAsync();
        var member = await SeedMemberAsync("Ada");

        foreach (var method in new[] { HttpMethod.Put, HttpMethod.Delete })
        {
            var response = await ApiClient.SendAsync(
                viewer.Client, method, Path(member.MemberId, action), token: null, body: null);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        Assert.Empty(await ListAsync(viewer, "following"));
        Assert.Empty(await ListAsync(viewer, "blocked"));
    }

    private static string Path(Guid memberId, string action) => $"/api/v1/leaderboard-members/{memberId}/{action}";

    private static async Task AssertNoContentAsync(Viewer viewer, HttpMethod method, Guid memberId, string action)
    {
        var response = await SendAsync(viewer, method, Path(memberId, action));
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    private static async Task<List<JsonElement>> ListAsync(Viewer viewer, string list) =>
        [.. (await GetAsync(viewer, "/api/v1/leaderboard/me")).GetProperty(list).EnumerateArray()];

    private async Task HideAsync(Guid userId)
    {
        await using var db = Factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"UPDATE leaderboard_members SET visible = FALSE WHERE user_id = {userId}", Ct);
    }

    private async Task AddChallengeAsync(Guid sender, Guid receiver)
    {
        await using var db = Factory.CreateDbContextForUser(sender);
        db.RivalChallenges.Add(new RivalChallenge
        {
            Id = Guid.NewGuid(),
            ReceiverUserId = receiver,
            CareerProfileKey = Backend,
            ChallengeKey = "distinct-in-order",
            Status = "open",
            CreatedAt = DateTimeOffset.UtcNow,
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(7),
        });
        await db.SaveChangesAsync(Ct);
    }
}
