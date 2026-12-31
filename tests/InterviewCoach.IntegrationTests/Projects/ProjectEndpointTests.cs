using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.Projects;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace InterviewCoach.IntegrationTests.Projects;

[Collection("api-progress")]
public sealed class ProjectEndpointTests(ApiFactory factory) : IAsyncLifetime
{
    private const string Profile = "dotnet-backend-engineer";
    private const string Key = "dotnet-loan-desk";
    private const string GetPath = "/api/v1/career-profiles/" + Profile + "/project";
    private const string ListPath = "/api/v1/projects";
    private const string Checks = "/api/v1/projects/" + Key + "/checks/";
    private const string Answers = "/api/v1/projects/" + Key + "/answers/";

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
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(GetPath, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(ListPath, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await ApiClient.SendAsync(anonymous, HttpMethod.Put, Checks + "s1-1", null, new { done = true })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await ApiClient.SendAsync(anonymous, HttpMethod.Put, Answers + "q1", null, new { answer = "x" })).StatusCode);

        var (client, token, userId) = await SignInAsync(host);
        Assert.Equal(HttpStatusCode.BadRequest, (await ApiClient.SendAsync(client, HttpMethod.Put, Checks + "s1-1", null, new { done = true })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ApiClient.SendAsync(client, HttpMethod.Put, Answers + "q1", null, new { answer = "x" })).StatusCode);
        Assert.Equal(0, await CountAsync(userId));

        foreach (var response in new[]
        {
            await client.GetAsync(GetPath, Ct),
            await client.GetAsync(ListPath, Ct),
            await CheckAsync(client, token, "s1-1", true),
            await AnswerAsync(client, token, "q1", "x"),
        })
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore, response.RequestMessage!.RequestUri!.ToString());
        }
    }

    [Theory]
    [InlineData("false", "true")]
    [InlineData("true", "false")]
    public async Task A_project_that_is_not_offered_is_not_found(string guidedProject, string draftProjects)
    {
        using var host = Host(guidedProject, draftProjects);
        var (client, token, userId) = await SignInAsync(host);

        var get = await client.GetAsync(GetPath, Ct);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal("PROJECT_NOT_FOUND", (await ApiClient.ReadJson(get)).GetProperty("code").GetString());
        Assert.Equal(0, (await ApiClient.ReadJson(await client.GetAsync(ListPath, Ct))).GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await CheckAsync(client, token, "s1-1", true)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AnswerAsync(client, token, "q1", "x")).StatusCode);
        Assert.Equal(0, await CountAsync(userId));
    }

    [Fact]
    public async Task An_offered_project_is_listed_and_read()
    {
        using var host = Host();
        var (client, _, _) = await SignInAsync(host);

        var listed = await ApiClient.ReadJson(await client.GetAsync(ListPath, Ct));
        Assert.Equal(1, listed.GetArrayLength());
        Assert.Equal(Profile, listed[0].GetProperty("profileKey").GetString());
        Assert.Equal(Key, listed[0].GetProperty("projectKey").GetString());

        var view = await ApiClient.ReadJson(await client.GetAsync(GetPath, Ct));
        Assert.Equal(8, view.GetProperty("project").GetProperty("steps").GetArrayLength());
        Assert.Equal(0, view.GetProperty("doneIds").GetArrayLength());
        Assert.Empty(view.GetProperty("answers").EnumerateObject());

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync("/api/v1/career-profiles/ai-engineer/project", Ct)).StatusCode);
    }

    [Fact]
    public async Task Ticks_are_added_and_removed_and_a_repeat_changes_nothing()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);

        foreach (var _ in new[] { 1, 2 })
        {
            var added = await CheckAsync(client, token, "s3-2", true);
            Assert.Equal(HttpStatusCode.OK, added.StatusCode);
            var body = await ApiClient.ReadJson(added);
            Assert.Equal("s3-2", body.GetProperty("itemId").GetString());
            Assert.True(body.GetProperty("done").GetBoolean());
        }

        Assert.Equal(1, await CountAsync(userId));
        Assert.Equal(["s3-2"], await DoneIdsAsync(client));

        foreach (var _ in new[] { 1, 2 })
        {
            Assert.Equal(HttpStatusCode.OK, (await CheckAsync(client, token, "s3-2", false)).StatusCode);
        }

        Assert.Equal(0, await CountAsync(userId));
    }

    [Fact]
    public async Task Answers_are_trimmed_cleared_and_limited()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);

        var saved = await ApiClient.ReadJson(await AnswerAsync(client, token, "q1", "  My note.  "));
        Assert.Equal("q1", saved.GetProperty("itemId").GetString());
        Assert.Equal("My note.", saved.GetProperty("answer").GetString());

        foreach (var body in new object[] { new { }, new { answer = (string?)null } })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await ApiClient.SendAsync(client, HttpMethod.Put, Answers + "q1", token, body)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await AnswerAsync(client, token, "q1", new string('a', 2001))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await AnswerAsync(client, token, "q1", "a\u0000b")).StatusCode);
        var read = await ApiClient.ReadJson(await client.GetAsync(GetPath, Ct));
        Assert.Equal("My note.", read.GetProperty("answers").GetProperty("q1").GetString());

        Assert.Equal(HttpStatusCode.OK, (await AnswerAsync(client, token, "q1", new string('a', 2000))).StatusCode);
        var cleared = await ApiClient.ReadJson(await AnswerAsync(client, token, "q1", "   "));
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("answer").ValueKind);
        Assert.Equal(0, await CountAsync(userId));
    }

    [Fact]
    public async Task A_bad_body_or_id_writes_nothing()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);

        foreach (var body in new object[] { new { }, new { done = (bool?)null } })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await ApiClient.SendAsync(client, HttpMethod.Put, Checks + "s1-1", token, body)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await CheckAsync(client, token, "q6", true)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await CheckAsync(client, token, "zz", true)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await AnswerAsync(client, token, "s3-2", "x")).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ApiClient.SendAsync(client, HttpMethod.Put, "/api/v1/projects/other/checks/s1-1", token, new { done = true })).StatusCode);
        Assert.Equal(0, await CountAsync(userId));
    }

    [Fact]
    public async Task A_user_never_reads_or_changes_the_rows_of_another()
    {
        using var host = Host();
        var (clientA, tokenA, userA) = await SignInAsync(host);
        var (clientB, tokenB, _) = await SignInAsync(host);
        await CheckAsync(clientA, tokenA, "s1-1", true);
        await AnswerAsync(clientA, tokenA, "q1", "Note from A.");

        var readB = await ApiClient.ReadJson(await clientB.GetAsync(GetPath, Ct));
        Assert.Equal(0, readB.GetProperty("doneIds").GetArrayLength());
        Assert.Empty(readB.GetProperty("answers").EnumerateObject());
        Assert.Equal(HttpStatusCode.OK, (await CheckAsync(clientB, tokenB, "s1-1", false)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await AnswerAsync(clientB, tokenB, "q1", "")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await CheckAsync(clientB, tokenB, "s1-1", true)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await AnswerAsync(clientB, tokenB, "q1", "Note from B.")).StatusCode);

        Assert.Equal(2, await CountAsync(userA));
        var readA = await ApiClient.ReadJson(await clientA.GetAsync(GetPath, Ct));
        Assert.Equal("Note from A.", readA.GetProperty("answers").GetProperty("q1").GetString());
    }

    [Fact]
    public async Task A_row_of_a_removed_item_is_not_returned()
    {
        using var host = Host();
        var (client, _, userId) = await SignInAsync(host);
        using (ApiFactory.UserScope(userId))
        {
            await using var db = factory.CreateDbContextForUser(userId);
            db.ProjectProgressItems.Add(new ProjectProgressItem
            {
                UserId = userId,
                ProjectKey = Key,
                ItemId = "s9-1",
                Kind = ProjectProgressItem.Check,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            });
            db.ProjectProgressItems.Add(new ProjectProgressItem
            {
                UserId = userId,
                ProjectKey = Key,
                ItemId = "q99",
                Kind = ProjectProgressItem.Answer,
                AnswerText = "Old note.",
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync(Ct);
        }

        Assert.Empty(await DoneIdsAsync(client));
        var read = await ApiClient.ReadJson(await client.GetAsync(GetPath, Ct));
        Assert.Empty(read.GetProperty("answers").EnumerateObject());
        Assert.Equal(2, await CountAsync(userId));
    }

    [Fact]
    public async Task Writes_at_the_same_moment_all_succeed()
    {
        using var host = Host();
        var (client, token, userId) = await SignInAsync(host);

        for (var round = 0; round < 20; round++)
        {
            await AssertAllOkAsync(CheckAsync(client, token, "s2-1", true), CheckAsync(client, token, "s2-1", false));

            await CheckAsync(client, token, "s2-1", true);
            await AssertAllOkAsync(CheckAsync(client, token, "s2-1", true), CheckAsync(client, token, "s2-1", false));

            await CheckAsync(client, token, "s2-1", true);
            await AssertAllOkAsync(CheckAsync(client, token, "s2-1", false), CheckAsync(client, token, "s2-1", false));

            await AssertAllOkAsync(CheckAsync(client, token, "s2-1", true), CheckAsync(client, token, "s2-1", true));
            Assert.Equal(1, await CountAsync(userId));
            await CheckAsync(client, token, "s2-1", false);

            await AssertAllOkAsync(AnswerAsync(client, token, "q2", "one"), AnswerAsync(client, token, "q2", "two"));
            Assert.Equal(1, await CountAsync(userId));

            await AssertAllOkAsync(AnswerAsync(client, token, "q2", "three"), AnswerAsync(client, token, "q2", ""));
            await AnswerAsync(client, token, "q2", "");
        }

        await AssertAllOkAsync(
            CheckAsync(client, token, "s1-1", true),
            CheckAsync(client, token, "s1-2", true),
            CheckAsync(client, token, "s1-3", true));
        Assert.Equal(3, await CountAsync(userId));
    }

    [Fact]
    public async Task Writes_add_no_points_or_assessments_and_answers_are_never_logged()
    {
        var logs = new CapturingLoggerProvider();
        using var host = Host().WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        var (client, token, userId) = await SignInAsync(host);
        var marker = $"private-project-marker-{Guid.NewGuid():N}";

        await CheckAsync(client, token, "s1-1", true);
        Assert.Equal(HttpStatusCode.OK, (await AnswerAsync(client, token, "q1", marker)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await AnswerAsync(client, token, "q1", marker + new string('a', 2001))).StatusCode);
        await AnswerAsync(client, token, "q1", marker + " again");
        await client.GetAsync(GetPath, Ct);

        Assert.NotEmpty(logs.Messages);
        Assert.DoesNotContain(logs.Messages, message => message.Contains(marker, StringComparison.Ordinal));
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        Assert.Equal(0, await db.ScoreEvents.CountAsync(Ct));
        Assert.Equal(0, await db.SkillAssessments.CountAsync(Ct));
    }

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> Host(
        string guidedProject = "true", string draftProjects = "true") =>
        factory.WithConfig(("Features:GuidedProject", guidedProject), ("Features:DraftProjects", draftProjects));

    private static Task<HttpResponseMessage> CheckAsync(HttpClient client, string token, string item, bool done) =>
        ApiClient.SendAsync(client, HttpMethod.Put, Checks + item, token, new { done });

    private static Task<HttpResponseMessage> AnswerAsync(HttpClient client, string token, string item, string answer) =>
        ApiClient.SendAsync(client, HttpMethod.Put, Answers + item, token, new { answer });

    private static async Task AssertAllOkAsync(params Task<HttpResponseMessage>[] requests) =>
        Assert.All(await Task.WhenAll(requests), response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));

    private static async Task<List<string?>> DoneIdsAsync(HttpClient client) =>
        (await ApiClient.ReadJson(await client.GetAsync(GetPath, Ct))).GetProperty("doneIds")
            .EnumerateArray().Select(id => id.GetString()).ToList();

    private async Task<(HttpClient Client, string Token, Guid UserId)> SignInAsync(
        Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> host)
    {
        var email = $"project-{Guid.NewGuid():N}@example.test";
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        await using var db = factory.CreateDbContext();
        var userId = await db.Users.Where(row => row.Email == email).Select(row => row.Id).SingleAsync(Ct);
        return (client, token, userId);
    }

    private async Task<int> CountAsync(Guid userId)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        return await db.ProjectProgressItems.CountAsync(Ct);
    }

    private async Task ClearAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM project_progress_items;", Ct);
    }
}
