using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Coding;
using InterviewCoach.Domain.Leaderboards;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Leaderboards;

[Collection("api")]
public sealed class RivalChallengeTests(ApiFactory factory) : LeaderboardTestData(factory)
{
    private const string Root = "/api/v1/rival-challenges";

    private static readonly IReadOnlyList<CodingChallenge> Challenges = CodingChallengeCatalog.Challenges
        .Where(challenge => challenge.CareerProfileKey == Backend)
        .OrderBy(challenge => challenge.Key, StringComparer.Ordinal)
        .ToList();

    [Fact]
    public async Task Send_shows_in_receivers_list_with_title_and_from_name()
    {
        var (sender, receiver) = await PairAsync();
        var before = DateTimeOffset.UtcNow;

        await AssertSentAsync(sender, receiver.MemberId, Challenges[0]);

        var item = Assert.Single(await ListAsync(receiver, "received"));
        Assert.Equal("Sender", item.GetProperty("from").GetString());
        Assert.Equal(Challenges[0].Key, item.GetProperty("challengeKey").GetString());
        Assert.Equal(Challenges[0].Title, item.GetProperty("challengeTitle").GetString());
        Assert.NotEmpty(item.GetProperty("profileName").GetString()!);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("cannotCount").ValueKind);
        Assert.InRange(
            item.GetProperty("expiresAt").GetDateTimeOffset(),
            before.AddDays(7).AddSeconds(-5), DateTimeOffset.UtcNow.AddDays(7).AddSeconds(5));
        var sent = Assert.Single(await ListAsync(sender, "sent"));
        Assert.Equal("Receiver", sent.GetProperty("to").GetString());
        Assert.Equal("open", sent.GetProperty("status").GetString());
        Assert.Empty(await ListAsync(sender, "received"));
        Assert.Empty(await ListAsync(receiver, "sent"));
    }

    [Fact]
    public async Task Send_to_a_receiver_who_passed_or_opened_succeeds_and_sent_item_has_no_reason()
    {
        var (sender, receiver) = await PairAsync(passes: 2);
        await SeedPassAsync(receiver.UserId, Challenges[0].Key);
        await SeedSolutionOpenAsync(receiver.UserId, Challenges[1].Key);

        await AssertSentAsync(sender, receiver.MemberId, Challenges[0]);
        await AssertSentAsync(sender, receiver.MemberId, Challenges[1]);

        var sent = await ListAsync(sender, "sent");
        // Newest first.
        Assert.Equal(
            [Challenges[1].Title, Challenges[0].Title],
            sent.Select(item => item.GetProperty("challengeTitle").GetString()));
        Assert.All(sent, item =>
        {
            Assert.Equal("open", item.GetProperty("status").GetString());
            Assert.False(item.TryGetProperty("cannotCount", out _));
        });
    }

    [Theory]
    [InlineData("already_passed")]
    [InlineData("solution_opened")]
    public async Task Receiver_sees_CannotCount(string reason)
    {
        var (sender, receiver) = await PairAsync();
        if (reason == "already_passed")
        {
            await SeedPassAsync(receiver.UserId, Challenges[0].Key);
        }

        // A receiver who passed and also opened the solution reads "already_passed".
        await SeedSolutionOpenAsync(receiver.UserId, Challenges[0].Key);
        await AssertSentAsync(sender, receiver.MemberId, Challenges[0]);

        var item = Assert.Single(await ListAsync(receiver, "received"));
        Assert.Equal(reason, item.GetProperty("cannotCount").GetString());
    }

    [Fact]
    public async Task Send_without_own_pass_returns_400()
    {
        var (sender, receiver) = await PairAsync();
        var otherProfile = CodingChallengeCatalog.Challenges.First(challenge => challenge.CareerProfileKey != Backend);
        await SeedPassAsync(sender.UserId, otherProfile.Key);

        foreach (var key in new[] { Challenges[1].Key, otherProfile.Key, "no-such-challenge" })
        {
            await AssertProblemAsync(
                await SendChallengeAsync(sender, receiver.MemberId, key),
                HttpStatusCode.BadRequest, "CHALLENGE_NOT_PASSED");
        }

        Assert.Empty(await ListAsync(sender, "sent"));
    }

    [Fact]
    public async Task Send_to_yourself_returns_400()
    {
        var (sender, _) = await PairAsync();

        await AssertProblemAsync(
            await SendChallengeAsync(sender, sender.MemberId, Challenges[0].Key),
            HttpStatusCode.BadRequest, "CANNOT_TARGET_SELF");
    }

    [Fact]
    public async Task Send_twice_returns_409()
    {
        var (sender, receiver) = await PairAsync();
        await AssertSentAsync(sender, receiver.MemberId, Challenges[0]);
        var id = (await ListAsync(receiver, "received"))[0].GetProperty("id").GetGuid();

        await AssertProblemAsync(
            await SendChallengeAsync(sender, receiver.MemberId, Challenges[0].Key),
            HttpStatusCode.Conflict, "CHALLENGE_ALREADY_SENT");

        // One challenge ever: a declined one does not open the way again.
        Assert.Equal(HttpStatusCode.NoContent, (await DeclineAsync(receiver, id)).StatusCode);
        await AssertProblemAsync(
            await SendChallengeAsync(sender, receiver.MemberId, Challenges[0].Key),
            HttpStatusCode.Conflict, "CHALLENGE_ALREADY_SENT");
    }

    [Fact]
    public async Task The_sixth_open_challenge_returns_409()
    {
        var (sender, receiver) = await PairAsync(passes: 7);
        foreach (var challenge in Challenges.Take(5))
        {
            await AssertSentAsync(sender, receiver.MemberId, challenge);
        }

        await AssertProblemAsync(
            await SendChallengeAsync(sender, receiver.MemberId, Challenges[5].Key),
            HttpStatusCode.Conflict, "CHALLENGE_LIMIT");

        // A challenge past its end time no longer counts as open.
        await EndByTimeAsync(sender.UserId, Challenges[0].Key);
        await AssertSentAsync(sender, receiver.MemberId, Challenges[5]);

        var id = (await ListAsync(receiver, "received"))[0].GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await DeclineAsync(receiver, id)).StatusCode);
        await AssertSentAsync(sender, receiver.MemberId, Challenges[6]);
    }

    [Fact]
    public async Task Two_parallel_sends_at_four_open_give_one_204_and_one_409()
    {
        var (sender, receiver) = await PairAsync(passes: 6);
        var second = await SeedMemberAsync("Second", points: 5);
        foreach (var challenge in Challenges.Take(4))
        {
            await AssertSentAsync(sender, receiver.MemberId, challenge);
        }

        var responses = await Task.WhenAll(
            SendChallengeAsync(sender, receiver.MemberId, Challenges[4].Key),
            SendChallengeAsync(sender, second.MemberId, Challenges[5].Key));

        var succeeded = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.NoContent);
        var refused = Assert.Single(responses, response => response != succeeded);
        await AssertProblemAsync(refused, HttpStatusCode.Conflict, "CHALLENGE_LIMIT");
    }

    [Fact]
    public async Task Sender_not_visible_returns_409()
    {
        var sender = await SignInMemberAsync(hiddenProfile: Backend, name: "Sender");
        var receiver = await SeedMemberAsync("Ada");
        await SeedPassAsync(sender.UserId, Challenges[0].Key);

        await AssertProblemAsync(
            await SendChallengeAsync(sender, receiver.MemberId, Challenges[0].Key),
            HttpStatusCode.Conflict, "SENDER_NOT_VISIBLE");

        // A user without a member row is not visible either.
        var stranger = await SignInAsync();
        await SeedPassAsync(stranger.UserId, Challenges[0].Key);
        await AssertProblemAsync(
            await SendChallengeAsync(stranger, receiver.MemberId, Challenges[0].Key),
            HttpStatusCode.Conflict, "SENDER_NOT_VISIBLE");
    }

    [Fact]
    public async Task Blocked_receiver_returns_404()
    {
        var (sender, receiver) = await PairAsync(passes: 2);
        await AssertSentAsync(sender, receiver.MemberId, Challenges[0]);
        Assert.Equal(HttpStatusCode.NoContent, (await SendAsync(
            receiver, HttpMethod.Put, $"/api/v1/leaderboard-members/{sender.MemberId}/block")).StatusCode);

        await AssertProblemAsync(
            await SendChallengeAsync(sender, receiver.MemberId, Challenges[1].Key),
            HttpStatusCode.NotFound, "MEMBER_NOT_FOUND");

        Assert.Empty(await ListAsync(receiver, "received"));
        var sent = Assert.Single(await ListAsync(sender, "sent"));
        Assert.Equal("Hidden member", sent.GetProperty("to").GetString());
        Assert.Equal("expired", sent.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Send_to_a_hidden_receiver_returns_404()
    {
        var (sender, _) = await PairAsync();
        var hidden = await SeedMemberAsync("Gone", visible: false);
        var switchedOff = await SeedMemberAsync("Switched Off", hiddenProfile: Backend);
        var elsewhere = await SeedMemberAsync("Elsewhere", selected: [Ai]);

        foreach (var memberId in new[] { hidden.MemberId, switchedOff.MemberId, elsewhere.MemberId, Guid.NewGuid() })
        {
            await AssertProblemAsync(
                await SendChallengeAsync(sender, memberId, Challenges[0].Key),
                HttpStatusCode.NotFound, "MEMBER_NOT_FOUND");
        }
    }

    [Fact]
    public async Task After_seven_days_the_challenge_reads_expired_and_leaves_Received()
    {
        var (sender, receiver) = await PairAsync();
        await AssertSentAsync(sender, receiver.MemberId, Challenges[0]);
        var id = (await ListAsync(receiver, "received"))[0].GetProperty("id").GetGuid();

        await EndByTimeAsync(sender.UserId, Challenges[0].Key);

        Assert.Empty(await ListAsync(receiver, "received"));
        var sent = Assert.Single(await ListAsync(sender, "sent"));
        Assert.Equal("expired", sent.GetProperty("status").GetString());
        await AssertProblemAsync(await DeclineAsync(receiver, id), HttpStatusCode.NotFound, "CHALLENGE_NOT_FOUND");
    }

    [Fact]
    public async Task Decline_sets_declined_and_a_second_decline_returns_404()
    {
        var (sender, receiver) = await PairAsync();
        await AssertSentAsync(sender, receiver.MemberId, Challenges[0]);
        var id = (await ListAsync(receiver, "received"))[0].GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.NoContent, (await DeclineAsync(receiver, id)).StatusCode);

        Assert.Empty(await ListAsync(receiver, "received"));
        var sent = Assert.Single(await ListAsync(sender, "sent"));
        Assert.Equal("declined", sent.GetProperty("status").GetString());
        await AssertProblemAsync(await DeclineAsync(receiver, id), HttpStatusCode.NotFound, "CHALLENGE_NOT_FOUND");
    }

    [Fact]
    public async Task Decline_by_sender_or_third_user_returns_404()
    {
        var (sender, receiver) = await PairAsync();
        var third = await SignInMemberAsync(name: "Third");
        await AssertSentAsync(sender, receiver.MemberId, Challenges[0]);
        var id = (await ListAsync(receiver, "received"))[0].GetProperty("id").GetGuid();

        foreach (var caller in new[] { sender, third })
        {
            await AssertProblemAsync(await DeclineAsync(caller, id), HttpStatusCode.NotFound, "CHALLENGE_NOT_FOUND");
        }

        Assert.Single(await ListAsync(receiver, "received"));
        Assert.Empty(await ListAsync(third, "sent"));
    }

    [Fact]
    public async Task Hiding_all_boards_expires_the_challenge_and_showing_again_keeps_it_expired()
    {
        var (sender, receiver) = await PairAsync();
        await AssertSentAsync(sender, receiver.MemberId, Challenges[0]);

        await SaveMeAsync(sender, new { visible = false });
        await SaveMeAsync(sender, new { visible = true });

        await AssertExpiredAsync(sender, receiver);
    }

    [Fact]
    public async Task Profile_switch_off_expires_it()
    {
        var (sender, receiver) = await PairAsync();
        await AssertSentAsync(sender, receiver.MemberId, Challenges[0]);

        // A switch for another profile changes nothing.
        await SaveMeAsync(receiver, new { profileVisibility = new Dictionary<string, bool> { [Ai] = false } });
        Assert.Single(await ListAsync(receiver, "received"));

        await SaveMeAsync(receiver, new { profileVisibility = new Dictionary<string, bool> { [Backend] = false } });

        await AssertExpiredAsync(sender, receiver);
    }

    [Fact]
    public async Task Deselecting_the_profile_expires_it()
    {
        var (sender, receiver) = await PairAsync();
        await AssertSentAsync(sender, receiver.MemberId, Challenges[0]);

        var response = await SendAsync(
            receiver, HttpMethod.Put, "/api/v1/career-profile-selections",
            new { profileKeys = new[] { Ai }, primaryProfileKey = Ai });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await AssertExpiredAsync(sender, receiver);
    }

    [Theory]
    [InlineData("leaderboard")]
    [InlineData("selection")]
    public async Task A_hide_waits_for_a_write_that_holds_the_social_lock(string route)
    {
        var viewer = await SignInMemberAsync();
        await using var db = Factory.CreateDbContext();
        await using var transaction = await db.Database.BeginTransactionAsync(Ct);
        var lockKey = $"social:{viewer.UserId}";
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))", Ct);

        var hide = route == "leaderboard"
            ? SendAsync(viewer, HttpMethod.Put, "/api/v1/leaderboard/me", new { visible = false })
            : SendAsync(
                viewer, HttpMethod.Put, "/api/v1/career-profile-selections",
                new { profileKeys = new[] { Ai }, primaryProfileKey = Ai });

        // A send holds this lock. A hide that does not wait can leave an open challenge behind.
        Assert.NotSame(hide, await Task.WhenAny(hide, Task.Delay(TimeSpan.FromSeconds(1), Ct)));

        await transaction.RollbackAsync(Ct);
        Assert.Equal(HttpStatusCode.OK, (await hide).StatusCode);
    }

    [Fact]
    public async Task Card_offers_passed_challenges_not_yet_sent_to_that_member()
    {
        var (sender, receiver) = await PairAsync(passes: 2);
        var second = await SeedMemberAsync("Second", points: 5);

        Assert.Equal(
            [(Challenges[0].Key, Challenges[0].Title), (Challenges[1].Key, Challenges[1].Title)],
            (await OfferedAsync(sender, receiver.MemberId)).Order());

        await AssertSentAsync(sender, receiver.MemberId, Challenges[0]);

        Assert.Equal([Challenges[1].Key], (await OfferedAsync(sender, receiver.MemberId)).Select(item => item.Key));
        Assert.Equal(2, (await OfferedAsync(sender, second.MemberId)).Count);
        Assert.Empty(await OfferedAsync(sender, sender.MemberId));
    }

    [Fact]
    public async Task Board_viewer_has_OpenChallenges()
    {
        var (sender, receiver) = await PairAsync(passes: 3);
        foreach (var challenge in Challenges.Take(3))
        {
            await AssertSentAsync(sender, receiver.MemberId, challenge);
        }

        await EndByTimeAsync(sender.UserId, Challenges[2].Key);

        Assert.Equal(2, await OpenChallengesAsync(receiver));
        Assert.Equal(0, await OpenChallengesAsync(sender));
    }

    [Fact]
    public async Task Responses_hold_no_user_id_email_or_google_name()
    {
        var (sender, receiver) = await PairAsync();
        await SetGoogleNameAsync(sender.UserId, "Sender Google Name");
        await SetGoogleNameAsync(receiver.UserId, "Receiver Google Name");
        await AssertSentAsync(sender, receiver.MemberId, Challenges[0]);

        foreach (var viewer in new[] { sender, receiver })
        {
            var text = await viewer.Client.GetStringAsync(Root, Ct);
            foreach (var secret in new[]
                     {
                         sender.UserId.ToString(), receiver.UserId.ToString(), sender.Email, receiver.Email,
                         "Google Name",
                     })
            {
                Assert.DoesNotContain(secret, text, StringComparison.OrdinalIgnoreCase);
            }
        }

        var response = await sender.Client.GetAsync(Root, Ct);
        Assert.True(response.Headers.CacheControl!.NoStore);
    }

    [Fact]
    public async Task Sent_item_of_a_hidden_receiver_is_named()
    {
        var (sender, receiver) = await PairAsync();
        await AssertSentAsync(sender, receiver.MemberId, Challenges[0]);

        await SaveMeAsync(receiver, new { visible = false });

        var sent = Assert.Single(await ListAsync(sender, "sent"));
        Assert.Equal("Hidden member", sent.GetProperty("to").GetString());
    }

    /// <summary>Two signed-in members. The sender passed the first <paramref name="passes"/> challenges.</summary>
    private async Task<(Viewer Sender, Viewer Receiver)> PairAsync(int passes = 1)
    {
        var sender = await SignInMemberAsync(name: "Sender");
        var receiver = await SignInMemberAsync(name: "Receiver");
        foreach (var challenge in Challenges.Take(passes))
        {
            await SeedPassAsync(sender.UserId, challenge.Key);
        }

        return (sender, receiver);
    }

    private static Task<HttpResponseMessage> SendChallengeAsync(Viewer sender, Guid memberId, string challengeKey) =>
        SendAsync(sender, HttpMethod.Post, Root, new { memberId, profileKey = Backend, challengeKey });

    private static async Task AssertSentAsync(Viewer sender, Guid memberId, CodingChallenge challenge) =>
        Assert.Equal(HttpStatusCode.NoContent, (await SendChallengeAsync(sender, memberId, challenge.Key)).StatusCode);

    private static Task<HttpResponseMessage> DeclineAsync(Viewer viewer, Guid id) =>
        SendAsync(viewer, HttpMethod.Post, $"{Root}/{id}/decline");

    private static async Task<List<JsonElement>> ListAsync(Viewer viewer, string list) =>
        (await GetAsync(viewer, Root)).GetProperty(list).EnumerateArray().ToList();

    private async Task AssertExpiredAsync(Viewer sender, Viewer receiver)
    {
        Assert.Empty(await ListAsync(receiver, "received"));
        var sent = Assert.Single(await ListAsync(sender, "sent"));
        Assert.Equal("expired", sent.GetProperty("status").GetString());

        // Stored, not only read as expired: showing again must not reopen it.
        await using var db = Factory.CreateDbContext();
        var row = await db.RivalChallenges.IgnoreQueryFilters().SingleAsync(item => item.UserId == sender.UserId, Ct);
        Assert.Equal("expired", row.Status);
        Assert.NotNull(row.ResolvedAt);
    }

    private static async Task SaveMeAsync(Viewer viewer, object body) =>
        Assert.Equal(
            HttpStatusCode.OK,
            (await SendAsync(viewer, HttpMethod.Put, "/api/v1/leaderboard/me", body)).StatusCode);

    private static async Task<List<(string Key, string Title)>> OfferedAsync(Viewer viewer, Guid memberId)
    {
        var card = await GetAsync(viewer, $"/api/v1/leaderboard-members/{memberId}");
        return card.GetProperty("profiles").EnumerateArray()
            .SelectMany(profile => profile.GetProperty("challenges").EnumerateArray())
            .Select(item => (item.GetProperty("key").GetString()!, item.GetProperty("title").GetString()!))
            .ToList();
    }

    private static async Task<int> OpenChallengesAsync(Viewer viewer) =>
        (await GetAsync(viewer, $"/api/v1/leaderboards/{Backend}"))
        .GetProperty("viewer").GetProperty("openChallenges").GetInt32();

    private async Task SeedSolutionOpenAsync(Guid userId, string challengeKey)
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

    private async Task EndByTimeAsync(Guid senderId, string challengeKey)
    {
        await using var db = Factory.CreateDbContext();
        var now = DateTimeOffset.UtcNow;
        await db.RivalChallenges.IgnoreQueryFilters()
            .Where(row => row.UserId == senderId && row.ChallengeKey == challengeKey)
            .ExecuteUpdateAsync(set => set
                .SetProperty(row => row.CreatedAt, now.AddDays(-8))
                .SetProperty(row => row.ExpiresAt, now.AddDays(-1)), Ct);
    }

    private async Task SetGoogleNameAsync(Guid userId, string name)
    {
        await using var db = Factory.CreateDbContext();
        await db.Users.Where(user => user.Id == userId)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.GoogleName, name), Ct);
    }
}
