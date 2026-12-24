using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Leaderboards;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.Leaderboards;
using InterviewCoach.Domain.Users;
using InterviewCoach.IntegrationTests.Infrastructure;
using InterviewCoach.IntegrationTests.Interviews;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Leaderboards;

/// <summary>Seed helpers. The base class empties the leaderboard tables before each test.</summary>
public abstract class LeaderboardTestData(ApiFactory factory) : InterviewTestBase(factory)
{
    protected const string Backend = "dotnet-backend-engineer";
    protected const string Ai = "ai-engineer";

    protected sealed record Seeded(Guid UserId, Guid MemberId, string Name, string Email);

    protected sealed record Viewer(HttpClient Client, string Token, Guid UserId, Guid MemberId, string Name, string Email);

    /// <summary>Noon on the Monday of this Manila week: a few seconds before or after it stay in the week.</summary>
    protected static DateTimeOffset ThisWeek() =>
        new DateTimeOffset(
            LeaderboardRules.WeekStart(DateTimeOffset.UtcNow).ToDateTime(new TimeOnly(12, 0)),
            ProgressActivityRules.ManilaOffset).ToUniversalTime();

    protected async Task<Seeded> SeedUserAsync(string name, string? googleName = null)
    {
        var id = Guid.NewGuid();
        var email = $"seed-{id:N}@example.test";
        await using var db = Factory.CreateDbContext();
        db.Users.Add(new User
        {
            Id = id,
            Email = email,
            GoogleName = googleName,
            OnboardingCompletedAt = DateTimeOffset.UtcNow,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync(Ct);
        return new Seeded(id, Guid.NewGuid(), name, email);
    }

    /// <summary>Selects the Career Profiles and adds a member row with a nickname.</summary>
    protected async Task JoinAsync(
        Seeded member,
        string[]? selected = null,
        bool visible = true,
        bool confirmed = true,
        string? hiddenProfile = null,
        string nameOption = "nickname")
    {
        await using var db = Factory.CreateDbContextForUser(member.UserId);
        var profiles = await db.CareerProfiles.ToListAsync(Ct);
        foreach (var key in selected ?? [Backend])
        {
            db.UserCareerProfiles.Add(new UserCareerProfile
            {
                UserId = member.UserId,
                CareerProfileId = profiles.Single(profile => profile.ProfileKey == key).Id,
                SelectedAt = DateTimeOffset.UtcNow,
            });
        }

        db.LeaderboardMembers.Add(new LeaderboardMember
        {
            UserId = member.UserId,
            PublicId = member.MemberId,
            NameOption = nameOption,
            GeneratedName = $"Learner {Random.Shared.Next(100000, 1000000)}",
            Nickname = member.Name,
            Visible = visible,
            NoticeSeenAt = confirmed ? DateTimeOffset.UtcNow : null,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        });
        if (hiddenProfile is not null)
        {
            db.LeaderboardProfileVisibility.Add(new LeaderboardProfileVisibility
            {
                UserId = member.UserId,
                CareerProfileKey = hiddenProfile,
                Visible = false,
            });
        }

        await db.SaveChangesAsync(Ct);
    }

    protected async Task<Seeded> SeedMemberAsync(
        string name,
        int points = 0,
        string[]? selected = null,
        bool visible = true,
        bool confirmed = true,
        string? hiddenProfile = null)
    {
        var member = await SeedUserAsync(name);
        await JoinAsync(member, selected, visible, confirmed, hiddenProfile);
        if (points > 0)
        {
            await SeedScoreAsync(member.UserId, points);
        }

        return member;
    }

    /// <summary>A coding pass, or an Interview when <paramref name="level"/> is set.</summary>
    protected async Task SeedScoreAsync(
        Guid userId, int points, DateTimeOffset? at = null, string? level = null, string profileKey = Backend,
        string source = ScoreSources.CodingPass)
    {
        var earnedAt = at ?? DateTimeOffset.UtcNow;
        await using var db = Factory.CreateDbContextForUser(userId);
        var interviewId = level is null ? (Guid?)null : (await SeedInterviewAsync(db, InterviewStatuses.Ended, profileKey: profileKey)).Id;
        db.ScoreEvents.Add(new ScoreEvent
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CareerProfileKey = profileKey,
            Source = level is null ? source : ScoreSources.InterviewReport,
            SourceKey = Guid.NewGuid().ToString("N"),
            InterviewId = interviewId,
            TargetLevel = level,
            Points = points,
            WeekStart = LeaderboardRules.WeekStart(earnedAt),
            EarnedAt = earnedAt,
        });
        await db.SaveChangesAsync(Ct);
    }

    /// <summary>The coding_pass event of one Coding Lab challenge.</summary>
    protected async Task SeedPassAsync(Guid userId, string challengeKey)
    {
        var challenge = CodingChallengeCatalog.Find(challengeKey)!.Challenge;
        await using var db = Factory.CreateDbContextForUser(userId);
        var now = DateTimeOffset.UtcNow;
        db.ScoreEvents.Add(new ScoreEvent
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CareerProfileKey = challenge.CareerProfileKey,
            Source = ScoreSources.CodingPass,
            SourceKey = challengeKey,
            Points = 10,
            WeekStart = LeaderboardRules.WeekStart(now),
            EarnedAt = now,
        });
        await db.SaveChangesAsync(Ct);
    }

    protected async Task<Viewer> SignInAsync(bool completeOnboarding = true)
    {
        var email = $"viewer-{Guid.NewGuid():N}@example.test";
        var (client, token) = await ApiClient.SignedInAsync(
            Factory.WithConfig(), email: email, completeOnboarding: completeOnboarding);
        await using var db = Factory.CreateDbContext();
        var userId = (await db.Users.SingleAsync(row => row.Email == email, Ct)).Id;
        return new Viewer(client, token, userId, Guid.NewGuid(), "Viewer", email);
    }

    /// <summary>A signed-in user who is a member.</summary>
    protected async Task<Viewer> SignInMemberAsync(
        int points = 0, bool visible = true, string[]? selected = null, string? hiddenProfile = null,
        string name = "Viewer")
    {
        // Nicknames are unique, so a second signed-in member needs its own name.
        var viewer = await SignInAsync() with { Name = name };
        await JoinAsync(
            new Seeded(viewer.UserId, viewer.MemberId, viewer.Name, viewer.Email),
            selected, visible, hiddenProfile: hiddenProfile);
        if (points > 0)
        {
            await SeedScoreAsync(viewer.UserId, points);
        }

        return viewer;
    }

    protected static Task<HttpResponseMessage> SendAsync(
        Viewer viewer, HttpMethod method, string path, object? body = null) =>
        ApiClient.SendAsync(viewer.Client, method, path, viewer.Token, body);

    protected static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    protected static async Task<JsonElement> GetAsync(Viewer viewer, string path)
    {
        var response = await viewer.Client.GetAsync(path, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    protected static async Task AssertProblemAsync(Viewer viewer, string path, HttpStatusCode status, string code)
    {
        await AssertProblemAsync(await viewer.Client.GetAsync(path, Ct), status, code);
    }

    protected async Task WaitForBlockedAsync(int count)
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
}
