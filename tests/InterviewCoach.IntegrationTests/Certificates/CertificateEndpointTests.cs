using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Coding;
using InterviewCoach.Domain.Coding;
using InterviewCoach.Domain.Leaderboards;
using InterviewCoach.Infrastructure.Leaderboards;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace InterviewCoach.IntegrationTests.Certificates;

[Collection("api-progress")]
public sealed class CertificateEndpointTests(ApiFactory factory) : IAsyncLifetime
{
    private const string DotNet = "dotnet-backend-engineer"; // 9 challenges, C#
    private const string Ai = "ai-engineer"; // 8 challenges, Python
    private const string Path = "/api/v1/certificates";
    private const string Setting = "Features:CodingCertificates";

    private static readonly DateTimeOffset Start = new(2026, 10, 1, 8, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await ClearAsync();

    public async ValueTask DisposeAsync() => await ClearAsync();

    [Fact]
    public async Task Routes_need_sign_in_antiforgery_and_are_never_cached()
    {
        using var host = Host();
        using var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        var one = $"{Path}/{Guid.NewGuid()}";
        foreach (var (method, path) in new[]
        {
            (HttpMethod.Get, Path), (HttpMethod.Post, Path), (HttpMethod.Get, one), (HttpMethod.Put, one + "/name"),
            (HttpMethod.Delete, one),
        })
        {
            var response = await ApiClient.SendAsync(anonymous, method, path, null, method == HttpMethod.Get ? null : new { });
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        var (client, token, userId) = await SignInAsync(host);
        await PassTrackAsync(userId, Ai);
        Assert.Equal(HttpStatusCode.BadRequest, (await ApiClient.SendAsync(client, HttpMethod.Post, Path, null, Body(Ai))).StatusCode);
        Assert.Equal(0, await CountAsync(userId));

        var created = await CreateAsync(client, token, Ai);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await ApiClient.ReadJson(created)).GetProperty("id").GetGuid();
        Assert.Equal($"{Path}/{id}", created.Headers.Location?.ToString());
        Assert.Equal(HttpStatusCode.BadRequest, (await ApiClient.SendAsync(client, HttpMethod.Put, $"{Path}/{id}/name", null, new { holderName = "Grace" })).StatusCode);
        Assert.Equal("Ada", (await ReadAsync(client, $"{Path}/{id}")).GetProperty("holderName").GetString());

        foreach (var response in new[]
        {
            await client.GetAsync(Path, Ct),
            await CreateAsync(client, token, Ai),
            await client.GetAsync($"{Path}/{id}", Ct),
            await RenameAsync(client, token, id, "Ada"),
            await client.GetAsync($"{Path}/{Guid.NewGuid()}", Ct),
            await ApiClient.SendAsync(client, HttpMethod.Delete, $"{Path}/{Guid.NewGuid()}", token, null),
        })
        {
            Assert.True(response.Headers.CacheControl?.NoStore, response.RequestMessage!.RequestUri!.ToString());
        }
    }

    [Fact]
    public async Task The_track_shows_what_is_passed_opened_and_next()
    {
        using var host = Host();
        var (client, _, userId) = await SignInAsync(host);
        var keys = Keys(DotNet);

        var empty = await ReadAsync(client, $"{Path}?careerProfileKey={DotNet}");
        Assert.True(empty.GetProperty("enabled").GetBoolean());
        Assert.Equal(0, empty.GetProperty("certificates").GetArrayLength());
        var track = empty.GetProperty("track");
        Assert.Equal(DotNet, track.GetProperty("careerProfileKey").GetString());
        Assert.Equal(".NET Backend Engineer", track.GetProperty("trackName").GetString());
        Assert.Equal("none", track.GetProperty("state").GetString());
        Assert.Equal(9, track.GetProperty("total").GetInt32());
        Assert.Equal(7, track.GetProperty("ownNeeded").GetInt32());
        Assert.Equal(keys[0], track.GetProperty("nextChallengeKey").GetString());

        await ViewAsync(userId, keys[1], Start);
        await PassAsync(userId, keys[0], Start.AddHours(1));
        await PassAsync(userId, keys[1], Start.AddHours(1));
        await PassAsync(userId, keys[3], Start.AddHours(1));

        var view = await ReadAsync(client, $"{Path}?careerProfileKey={DotNet}");
        track = view.GetProperty("track");
        Assert.Equal("in_progress", track.GetProperty("state").GetString());
        Assert.Equal([keys[0], keys[1], keys[3]], Strings(track, "passedKeys"));
        Assert.Equal(2, track.GetProperty("ownPassed").GetInt32());
        Assert.Equal([keys[1]], Strings(track, "openedBeforePass"));
        Assert.Equal(keys[2], track.GetProperty("nextChallengeKey").GetString());
        Assert.Equal([".NET Backend Engineer"], Strings(view, "closedByDataDeletion"));

        await ViewAsync(userId, keys[4], Start);
        await ViewAsync(userId, keys[5], Start);
        view = await ReadAsync(client, $"{Path}?careerProfileKey={DotNet}");
        Assert.Equal("not_possible", view.GetProperty("track").GetProperty("state").GetString());
        Assert.Empty(Strings(view, "closedByDataDeletion"));
    }

    [Fact]
    public async Task There_is_no_track_without_a_key_a_track_or_the_feature()
    {
        using var host = Host();
        var (client, _, userId) = await SignInAsync(host);
        foreach (var key in Keys(DotNet).Take(3))
        {
            await PassAsync(userId, key, Start);
        }

        foreach (var path in new[] { Path, $"{Path}?careerProfileKey=engineering-manager" })
        {
            var view = await ReadAsync(client, path);
            Assert.Equal(JsonValueKind.Null, view.GetProperty("track").ValueKind);
            Assert.Equal([".NET Backend Engineer"], Strings(view, "closedByDataDeletion"));
        }

        TurnOff(host);
        var off = await ReadAsync(client, $"{Path}?careerProfileKey={DotNet}");
        Assert.False(off.GetProperty("enabled").GetBoolean());
        Assert.Equal(JsonValueKind.Null, off.GetProperty("track").ValueKind);
        Assert.Empty(Strings(off, "closedByDataDeletion"));
    }

    [Theory]
    [InlineData(Ai, "python", 2, 8)]
    [InlineData(DotNet, "csharp", 2, 9)]
    public async Task A_passed_track_gives_a_certificate_with_a_copy_of_the_facts(
        string profile, string language, int opened, int total)
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        var keys = Keys(profile);
        for (var index = 0; index < keys.Count; index++)
        {
            if (index < opened)
            {
                await ViewAsync(userId, keys[index], Start.AddMinutes(-1));
            }

            await PassAsync(userId, keys[index], Start.AddDays(index));
        }

        var response = await CreateAsync(client, token, profile, "  Ada  ");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var certificate = await ApiClient.ReadJson(response);
        Assert.Equal("coding_track", certificate.GetProperty("kind").GetString());
        Assert.Equal(profile, certificate.GetProperty("careerProfileKey").GetString());
        Assert.Equal("Ada", certificate.GetProperty("holderName").GetString());
        Assert.Matches("^[A-HJ-NP-Z2-9]{4}(-[A-HJ-NP-Z2-9]{4}){3}$", certificate.GetProperty("code").GetString());
        Assert.NotEqual(default, certificate.GetProperty("issuedAt").GetDateTimeOffset());
        var facts = certificate.GetProperty("facts");
        Assert.Equal(CodingChallengeCatalog.Get(keys[0]).Challenge.CareerProfileDisplayName, facts.GetProperty("trackName").GetString());
        Assert.Equal([language], Strings(facts, "languages"));
        Assert.Equal(total, facts.GetProperty("total").GetInt32());
        Assert.Equal(total - opened, facts.GetProperty("ownPassed").GetInt32());
        Assert.Equal(Start, facts.GetProperty("firstPassAt").GetDateTimeOffset());
        Assert.Equal(Start.AddDays(total - 1), facts.GetProperty("lastPassAt").GetDateTimeOffset());

        var view = await ReadAsync(client, $"{Path}?careerProfileKey={profile}");
        Assert.Equal("created", view.GetProperty("track").GetProperty("state").GetString());
        Assert.Equal(1, view.GetProperty("certificates").GetArrayLength());

        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        var row = await db.Certificates.SingleAsync(Ct);
        Assert.Equal(1, row.RulesVersion);
        Assert.Null(row.TargetLevel);
        using var stored = JsonDocument.Parse(row.Facts);
        Assert.Equal(
            ["firstPassAt", "languages", "lastPassAt", "ownPassed", "total", "trackName"],
            stored.RootElement.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task A_track_that_is_not_earned_gives_no_certificate()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        var keys = Keys(Ai);
        // 5 own passes of 8.
        foreach (var key in keys.Take(3))
        {
            await ViewAsync(userId, key, Start.AddMinutes(-1));
        }

        foreach (var key in keys)
        {
            await PassAsync(userId, key, Start);
        }

        await AssertRefusedAsync(await CreateAsync(client, token, Ai), "CERTIFICATE_NOT_EARNED");
        await AssertRefusedAsync(await CreateAsync(client, token, "no-such-profile"), "CERTIFICATE_NOT_EARNED");
        // PostgreSQL refuses a NUL character, so the key must not reach a query.
        await AssertRefusedAsync(await CreateAsync(client, token, "ai\0"), "CERTIFICATE_NOT_EARNED");
        await AssertRefusedAsync(await CreateAsync(client, token, null), "CERTIFICATE_NOT_EARNED");

        // 8 own passes, but one is a failed attempt and one passed only some tests.
        var (other, otherToken, otherId) = await SignInAsync(host);
        foreach (var key in keys.Take(6))
        {
            await PassAsync(otherId, key, Start);
        }

        await PassAsync(otherId, keys[6], Start, status: "failed");
        await PassAsync(otherId, keys[7], Start, passedTests: 2);
        await AssertRefusedAsync(await CreateAsync(other, otherToken, Ai), "CERTIFICATE_NOT_EARNED");
        Assert.Equal(0, await CountAsync(userId) + await CountAsync(otherId));
    }

    [Fact]
    public async Task A_wrong_input_is_refused_before_anything_else()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        await PassTrackAsync(userId, Ai);

        await AssertInvalidAsync(await PostAsync(client, token, new { kind = "practice_interview", careerProfileKey = Ai, holderName = "Ada" }), "kind");
        await AssertInvalidAsync(await PostAsync(client, token, new { kind = "coding_track", careerProfileKey = Ai, targetLevel = "senior", holderName = "Ada" }), "targetLevel");
        await AssertInvalidAsync(await CreateAsync(client, token, Ai, "example.com"), "holderName");
        Assert.Equal(HttpStatusCode.BadRequest, (await ApiClient.SendAsync(client, HttpMethod.Post, Path, token, null)).StatusCode);
        Assert.Equal(0, await CountAsync(userId));

        await CreateAsync(client, token, Ai);
        await AssertInvalidAsync(await CreateAsync(client, token, Ai, "A"), "holderName");
    }

    [Fact]
    public async Task A_second_create_gives_the_first_certificate_and_off_creates_none()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        await PassTrackAsync(userId, Ai);
        var first = await ApiClient.ReadJson(await CreateAsync(client, token, Ai));

        TurnOff(host);
        var again = await CreateAsync(client, token, Ai, "Grace");

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        var second = await ApiClient.ReadJson(again);
        Assert.Equal(first.GetProperty("id").GetGuid(), second.GetProperty("id").GetGuid());
        Assert.Equal(first.GetProperty("code").GetString(), second.GetProperty("code").GetString());
        Assert.Equal("Ada", second.GetProperty("holderName").GetString());
        await PassTrackAsync(userId, DotNet);
        await AssertRefusedAsync(await CreateAsync(client, token, DotNet), "CERTIFICATE_NOT_OFFERED");
        Assert.Equal(1, await CountAsync(userId));
    }

    [Fact]
    public async Task Creates_at_the_same_moment_give_one_certificate()
    {
        using var host = Host();
        for (var round = 0; round < 5; round++)
        {
            var (client, token, userId) = await SignInAsync(host);
            await PassTrackAsync(userId, Ai);

            var responses = await Task.WhenAll(CreateAsync(client, token, Ai), CreateAsync(client, token, Ai));

            Assert.Equal(
                [HttpStatusCode.OK, HttpStatusCode.Created],
                responses.Select(response => response.StatusCode).Order());
            var codes = await Task.WhenAll(responses.Select(async response =>
                (await ApiClient.ReadJson(response)).GetProperty("code").GetString()));
            Assert.Equal(codes[0], codes[1]);
            Assert.Equal(1, await CountAsync(userId));
        }
    }

    [Fact]
    public async Task A_create_that_waits_for_the_lock_reads_the_passes_after_the_wait()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        await PassTrackAsync(userId, Ai);
        await using var holder = factory.CreateDbContext();
        await using var hold = await holder.Database.BeginTransactionAsync(Ct);
        await ScoreEventWriter.LockAsync(holder, userId, Ct);
        var create = CreateAsync(client, token, Ai);
        await WaitForBlockedAsync(factory);
        // Delete data removes the passes while the create waits.
        await using (var db = factory.CreateDbContext())
        {
            await db.CodingAttempts.IgnoreQueryFilters().Where(row => row.UserId == userId).ExecuteDeleteAsync(Ct);
        }

        await hold.CommitAsync(Ct);

        await AssertRefusedAsync(await create, "CERTIFICATE_NOT_EARNED");
        Assert.Equal(0, await CountAsync(userId));
    }

    [Fact]
    public async Task Later_events_leave_the_facts_as_they_are()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        await PassTrackAsync(userId, Ai);
        var created = await ApiClient.ReadJson(await CreateAsync(client, token, Ai));
        var key = Keys(Ai)[0];

        await PassAsync(userId, key, Start.AddDays(30), status: "failed");
        await PassAsync(userId, key, Start.AddDays(31));
        await ViewAsync(userId, key, Start.AddDays(32));

        var read = await ReadAsync(client, $"{Path}/{created.GetProperty("id").GetGuid()}");
        Assert.Equal(created.GetProperty("facts").GetRawText(), read.GetProperty("facts").GetRawText());
    }

    [Fact]
    public async Task The_owner_reads_and_renames_with_the_feature_off_and_others_cannot()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);
        var (other, otherToken, _) = await SignInAsync(host);
        await PassTrackAsync(userId, Ai);
        var id = (await ApiClient.ReadJson(await CreateAsync(client, token, Ai))).GetProperty("id").GetGuid();
        TurnOff(host);

        var renamed = await RenameAsync(client, token, id, " J.R. Smith ");
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.Equal("J.R. Smith", (await ApiClient.ReadJson(renamed)).GetProperty("holderName").GetString());
        await AssertInvalidAsync(await RenameAsync(client, token, id, "example.com"), "holderName");
        Assert.Equal("J.R. Smith", (await ReadAsync(client, $"{Path}/{id}")).GetProperty("holderName").GetString());
        Assert.Equal(1, (await ReadAsync(client, Path)).GetProperty("certificates").GetArrayLength());

        foreach (var response in new[]
        {
            await other.GetAsync($"{Path}/{id}", Ct),
            await RenameAsync(other, otherToken, id, "Grace"),
            await client.GetAsync($"{Path}/{Guid.NewGuid()}", Ct),
        })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("CERTIFICATE_NOT_FOUND", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        }

        Assert.Equal(0, (await ReadAsync(other, Path)).GetProperty("certificates").GetArrayLength());
    }

    [Fact]
    public async Task The_name_is_never_logged()
    {
        var logs = new CapturingLoggerProvider();
        using var host = Host().WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        var (client, token, userId) = await SignInAsync(host);
        await PassTrackAsync(userId, Ai);

        var created = await ApiClient.ReadJson(await CreateAsync(client, token, Ai, "Qzvxmarker"));
        await RenameAsync(client, token, created.GetProperty("id").GetGuid(), "Wkjhmarker");
        await client.GetAsync(Path, Ct);

        Assert.NotEmpty(logs.Messages);
        Assert.DoesNotContain(logs.Messages, message =>
            message.Contains("Qzvxmarker", StringComparison.Ordinal) || message.Contains("Wkjhmarker", StringComparison.Ordinal));
    }

    private WebApplicationFactory<Program> Host() => factory.WithConfig((Setting, "true"));

    // The server reads the setting on each request (R43).
    private static void TurnOff(WebApplicationFactory<Program> host) =>
        host.Services.GetRequiredService<IConfiguration>()[Setting] = "false";

    private static List<string> Keys(string profile) => CodingChallengeCatalog.PublicViews
        .Where(challenge => challenge.CareerProfileKey == profile)
        .Select(challenge => challenge.Key)
        .ToList();

    private static object Body(string? profile, string name = "Ada") =>
        new { kind = "coding_track", careerProfileKey = profile, holderName = name };

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string token, object body) =>
        ApiClient.SendAsync(client, HttpMethod.Post, Path, token, body);

    private static Task<HttpResponseMessage> CreateAsync(HttpClient client, string token, string? profile, string name = "Ada") =>
        PostAsync(client, token, Body(profile, name));

    private static Task<HttpResponseMessage> RenameAsync(HttpClient client, string token, Guid id, string name) =>
        ApiClient.SendAsync(client, HttpMethod.Put, $"{Path}/{id}/name", token, new { holderName = name });

    private static async Task<JsonElement> ReadAsync(HttpClient client, string path)
    {
        var response = await client.GetAsync(path, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static List<string?> Strings(JsonElement element, string property) =>
        element.GetProperty(property).EnumerateArray().Select(item => item.GetString()).ToList();

    private static async Task AssertRefusedAsync(HttpResponseMessage response, string code)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(code, (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    private static async Task AssertInvalidAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await ApiClient.ReadJson(response)).GetProperty("errors");
        Assert.Equal([field], errors.EnumerateObject().Select(property => property.Name));
    }

    private async Task<(HttpClient Client, string Token, Guid UserId)> SignInAsync(WebApplicationFactory<Program> host)
    {
        var email = $"certificate-{Guid.NewGuid():N}@example.test";
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        await using var db = factory.CreateDbContext();
        var userId = await db.Users.Where(row => row.Email == email).Select(row => row.Id).SingleAsync(Ct);
        return (client, token, userId);
    }

    private async Task PassTrackAsync(Guid userId, string profile)
    {
        foreach (var key in Keys(profile))
        {
            await PassAsync(userId, key, Start);
        }
    }

    private async Task PassAsync(Guid userId, string key, DateTimeOffset at, string status = "passed", int passedTests = 3)
    {
        var challenge = CodingChallengeCatalog.Get(key).Challenge;
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        db.CodingAttempts.Add(new CodingAttempt
        {
            UserId = userId,
            Id = Guid.NewGuid(),
            ChallengeKey = key,
            Language = challenge.Language,
            CareerProfileKey = challenge.CareerProfileKey,
            Code = "x",
            Status = status,
            PassedTests = passedTests,
            TotalTests = 3,
            CreatedAt = at,
        });
        await db.SaveChangesAsync(Ct);
    }

    private async Task ViewAsync(Guid userId, string key, DateTimeOffset at)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        db.CodingSolutionOpens.Add(new CodingSolutionOpen
        {
            UserId = userId,
            CareerProfileKey = CodingChallengeCatalog.Get(key).Challenge.CareerProfileKey,
            ChallengeKey = key,
            FirstViewedAt = at,
        });
        await db.SaveChangesAsync(Ct);
    }

    private async Task<int> CountAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        return await db.Certificates.CountAsync(Ct);
    }

    internal static async Task WaitForBlockedAsync(ApiFactory factory)
    {
        await using var db = factory.CreateDbContext();
        for (var attempt = 0; attempt < 200; attempt++)
        {
            var blocked = await db.Database.SqlQuery<int>(
                $"""
                SELECT count(*)::int AS "Value" FROM pg_stat_activity
                WHERE datname = current_database() AND wait_event_type = 'Lock'
                """).SingleAsync(Ct);
            if (blocked > 0)
            {
                return;
            }

            await Task.Delay(50, Ct);
        }

        Assert.Fail("No database session waits for the lock.");
    }

    private async Task ClearAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM certificates;", Ct);
    }
}
