using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.Study;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Drills;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace InterviewCoach.IntegrationTests.Study;

[Collection("api-study")]
public sealed class ExplainBackAttemptTests(ApiFactory factory) : IAsyncLifetime
{
    private const string DefaultExplainBackJson = """
        [{"id":"e1","prompt":"Explain caching","keyPoints":["Stores results","Cuts latency","Needs invalidation"],"modelAnswer":"Caching keeps results.","citations":[]},{"id":"e2","prompt":"Explain queues","keyPoints":["Buffers work","Decouples services"],"modelAnswer":"Queues buffer work.","citations":[]}]
        """;

    private static readonly DateTimeOffset Base = new(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM study_explain_back_attempts;", Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM study_explain_back_attempts;", Ct);
    }

    [Fact]
    public async Task Save_returns_201_with_view_and_location()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("explain-save");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var (_, lessonId) = await SeedLessonAsync(userId, DefaultExplainBackJson);

        var response = await PostAttemptAsync(client, token, lessonId, new
        {
            promptId = " e1 ",
            explanation = "  It keeps results  ",
            checkedKeyPointIndexes = new[] { 2, 0 },
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(
            $"/api/v1/study-lessons/{lessonId}/explain-back-attempts",
            response.Headers.Location?.OriginalString);
        var body = await ApiClient.ReadJson(response);
        Assert.NotEqual(Guid.Empty, body.GetProperty("id").GetGuid());
        Assert.Equal("e1", body.GetProperty("promptId").GetString());
        Assert.Equal("It keeps results", body.GetProperty("explanation").GetString());
        Assert.Equal(
            [0, 2],
            body.GetProperty("checkedKeyPointIndexes").EnumerateArray().Select(item => item.GetInt32()).ToArray());
        Assert.Equal(2, body.GetProperty("checkedCount").GetInt32());
        Assert.Equal(3, body.GetProperty("keyPointCount").GetInt32());
        Assert.Equal(Base, body.GetProperty("createdAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Save_collects_field_errors()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("explain-validation");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var (_, lessonId) = await SeedLessonAsync(userId, DefaultExplainBackJson);

        var unknownPrompt = await PostAttemptAsync(client, token, lessonId, new
        {
            promptId = "e9",
            explanation = "   ",
        });
        await AssertValidationErrorsAsync(
            unknownPrompt,
            ("promptId", "Choose an Explain it back prompt."),
            ("explanation", "Write your explanation first."));

        var tooLong = await PostAttemptAsync(client, token, lessonId, new
        {
            promptId = "e2",
            explanation = new string('a', 2001),
            checkedKeyPointIndexes = new[] { 0, 0 },
        });
        await AssertValidationErrorsAsync(
            tooLong,
            ("explanation", "Keep your explanation to 2,000 characters or fewer."),
            ("checkedKeyPointIndexes", "Choose key points from the list."));

        var outOfRange = await PostAttemptAsync(client, token, lessonId, new
        {
            promptId = "e2",
            explanation = "Buffers work",
            checkedKeyPointIndexes = new[] { 2 },
        });
        await AssertValidationErrorsAsync(outOfRange, ("checkedKeyPointIndexes", "Choose key points from the list."));

        var negative = await PostAttemptAsync(client, token, lessonId, new
        {
            promptId = "e2",
            explanation = "Buffers work",
            checkedKeyPointIndexes = new[] { -1 },
        });
        await AssertValidationErrorsAsync(negative, ("checkedKeyPointIndexes", "Choose key points from the list."));

        var missingChecks = await PostAttemptAsync(client, token, lessonId, new
        {
            promptId = "e2",
            explanation = "Buffers work",
        });
        Assert.Equal(HttpStatusCode.Created, missingChecks.StatusCode);
        var saved = await ApiClient.ReadJson(missingChecks);
        Assert.Empty(saved.GetProperty("checkedKeyPointIndexes").EnumerateArray());
        Assert.Equal(0, saved.GetProperty("checkedCount").GetInt32());
        Assert.Equal(2, saved.GetProperty("keyPointCount").GetInt32());
    }

    [Fact]
    public async Task Malformed_stored_prompts_give_400_not_500()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("explain-malformed");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var (_, malformedLessonId) = await SeedLessonAsync(
            userId,
            """
            [{"id":"e123456789012345678901","prompt":"P","keyPoints":["A","B"],"modelAnswer":"M"},{"id":"e1","prompt":"P","keyPoints":["A"," "],"modelAnswer":"M"}]
            """);
        var (_, emptyLessonId) = await SeedLessonAsync(userId, "[]");

        var longId = await PostAttemptAsync(client, token, malformedLessonId, new
        {
            promptId = "e123456789012345678901",
            explanation = "Explanation",
        });
        await AssertValidationErrorsAsync(longId, ("promptId", "Choose an Explain it back prompt."));

        var oneKeyPoint = await PostAttemptAsync(client, token, malformedLessonId, new
        {
            promptId = "e1",
            explanation = "Explanation",
        });
        await AssertValidationErrorsAsync(oneKeyPoint, ("promptId", "Choose an Explain it back prompt."));

        var noPrompts = await PostAttemptAsync(client, token, emptyLessonId, new
        {
            promptId = "e1",
            explanation = "Explanation",
        });
        await AssertValidationErrorsAsync(noPrompts, ("promptId", "Choose an Explain it back prompt."));
    }

    [Fact]
    public async Task Unknown_or_other_users_lesson_is_404()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var emailA = UniqueEmail("explain-owner");
        var emailB = UniqueEmail("explain-other");
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: emailB);
        var userIdA = await UserIdAsync(emailA);
        var (_, lessonId) = await SeedLessonAsync(userIdA, DefaultExplainBackJson);
        var missingId = Guid.NewGuid();

        await AssertLessonNotFoundAsync(await PostAttemptAsync(clientA, tokenA, missingId, new
        {
            promptId = "e1",
            explanation = "Explanation",
        }));
        await AssertLessonNotFoundAsync(await clientA.GetAsync(
            $"/api/v1/study-lessons/{missingId}/explain-back-attempts", Ct));

        await AssertLessonNotFoundAsync(await PostAttemptAsync(clientB, tokenB, lessonId, new
        {
            promptId = "e1",
            explanation = "Explanation",
        }));
        await AssertLessonNotFoundAsync(await clientB.GetAsync(
            $"/api/v1/study-lessons/{lessonId}/explain-back-attempts", Ct));

        var list = await GetAttemptsAsync(clientA, lessonId);
        Assert.Empty(list.EnumerateArray());
    }

    [Fact]
    public async Task Retention_keeps_newest_ten_per_prompt()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("explain-retention");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var (_, lessonId) = await SeedLessonAsync(userId, DefaultExplainBackJson);

        for (var index = 0; index < 12; index++)
        {
            clock.Now = Base.AddMinutes(index);
            var saved = await PostAttemptAsync(client, token, lessonId, new
            {
                promptId = "e1",
                explanation = $"Attempt {index}",
                checkedKeyPointIndexes = new[] { 0 },
            });
            Assert.Equal(HttpStatusCode.Created, saved.StatusCode);
        }

        clock.Now = Base.AddMinutes(12);
        var second = await PostAttemptAsync(client, token, lessonId, new
        {
            promptId = "e2",
            explanation = "Queues",
            checkedKeyPointIndexes = new[] { 0, 1 },
        });
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);

        await WithUserDbAsync(userId, async db =>
        {
            Assert.Equal(10, await db.StudyExplainBackAttempts.CountAsync(row => row.PromptId == "e1", Ct));
            Assert.Equal(1, await db.StudyExplainBackAttempts.CountAsync(row => row.PromptId == "e2", Ct));
            return true;
        });

        var list = (await GetAttemptsAsync(client, lessonId)).EnumerateArray().ToList();
        Assert.Equal(11, list.Count);
        Assert.Equal("e2", list[0].GetProperty("promptId").GetString());
        var e1Explanations = list.Where(item => item.GetProperty("promptId").GetString() == "e1")
            .Select(item => item.GetProperty("explanation").GetString())
            .ToList();
        Assert.Equal(
            ["Attempt 11", "Attempt 10", "Attempt 9", "Attempt 8", "Attempt 7", "Attempt 6", "Attempt 5", "Attempt 4", "Attempt 3", "Attempt 2"],
            e1Explanations);
    }

    [Fact]
    public async Task Concurrent_saves_at_ten_both_succeed()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("explain-concurrent");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var (_, lessonId) = await SeedLessonAsync(userId, DefaultExplainBackJson);
        for (var index = 0; index < 10; index++)
        {
            await SeedAttemptAsync(userId, lessonId, "e1", Base.AddMinutes(-20 + index), $"Seed {index}");
        }

        var responses = await Task.WhenAll(
            PostAttemptAsync(client, token, lessonId, new
            {
                promptId = "e1",
                explanation = "Concurrent A",
                checkedKeyPointIndexes = new[] { 0 },
            }),
            PostAttemptAsync(client, token, lessonId, new
            {
                promptId = "e1",
                explanation = "Concurrent B",
                checkedKeyPointIndexes = new[] { 0 },
            }));

        var returnedIds = new List<Guid>();
        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            returnedIds.Add((await ApiClient.ReadJson(response)).GetProperty("id").GetGuid());
        }

        await WithUserDbAsync(userId, async db =>
        {
            var storedIds = await db.StudyExplainBackAttempts
                .Where(row => row.PromptId == "e1")
                .Select(row => row.Id)
                .ToListAsync(Ct);
            foreach (var id in returnedIds)
            {
                Assert.Contains(id, storedIds);
            }

            Assert.Contains(storedIds.Count, new[] { 10, 11 });
            return true;
        });

        var list = (await GetAttemptsAsync(client, lessonId)).EnumerateArray().ToList();
        Assert.True(list.Count(item => item.GetProperty("promptId").GetString() == "e1") <= 10);
    }

    [Fact]
    public async Task List_reads_bad_checked_json_as_empty()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("explain-bad-json");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var (_, lessonId) = await SeedLessonAsync(userId, DefaultExplainBackJson);
        await SeedAttemptAsync(userId, lessonId, "e1", Base.AddMinutes(-2), "Bad object", "{\"x\":1}");
        await SeedAttemptAsync(userId, lessonId, "e2", Base.AddMinutes(-1), "Bad array", "[\"a\"]");

        var list = (await GetAttemptsAsync(client, lessonId)).EnumerateArray().ToList();
        Assert.Equal(2, list.Count);
        foreach (var item in list)
        {
            Assert.Empty(item.GetProperty("checkedKeyPointIndexes").EnumerateArray());
            Assert.Equal(1, item.GetProperty("checkedCount").GetInt32());
            Assert.Equal(2, item.GetProperty("keyPointCount").GetInt32());
        }
    }

    [Fact]
    public async Task Save_writes_only_the_attempt()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("explain-isolated");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var (_, lessonId) = await SeedLessonAsync(userId, DefaultExplainBackJson);

        var before = await SnapshotAsync(userId, lessonId);
        var response = await PostAttemptAsync(client, token, lessonId, new
        {
            promptId = "e1",
            explanation = "It keeps results",
            checkedKeyPointIndexes = new[] { 0 },
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var after = await SnapshotAsync(userId, lessonId);

        Assert.Equal(before with { StudyExplainBackAttempts = 1 }, after);
    }

    [Fact]
    public async Task Save_does_not_log_explanation()
    {
        var logs = new CapturingLoggerProvider();
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClockAndLogs(clock, logs);
        var email = UniqueEmail("explain-logs");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var (_, lessonId) = await SeedLessonAsync(userId, DefaultExplainBackJson);
        var marker = $"private-explanation-marker-{Guid.NewGuid():N}";

        var response = await PostAttemptAsync(client, token, lessonId, new
        {
            promptId = "e1",
            explanation = marker,
            checkedKeyPointIndexes = new[] { 0 },
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.DoesNotContain(logs.Messages, message => message.Contains(marker, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Saved_attempt_is_listed_from_a_new_client()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("explain-new-client");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var (_, lessonId) = await SeedLessonAsync(userId, DefaultExplainBackJson);

        var saved = await PostAttemptAsync(client, token, lessonId, new
        {
            promptId = "e1",
            explanation = "It keeps results",
            checkedKeyPointIndexes = new[] { 0, 2 },
        });
        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);
        var savedId = (await ApiClient.ReadJson(saved)).GetProperty("id").GetGuid();

        var (secondClient, _) = await ApiClient.SignedInAsync(host, email: email);
        var list = (await GetAttemptsAsync(secondClient, lessonId)).EnumerateArray().ToList();
        var attempt = Assert.Single(list);
        Assert.Equal(savedId, attempt.GetProperty("id").GetGuid());
        Assert.Equal("It keeps results", attempt.GetProperty("explanation").GetString());
    }

    [Fact]
    public async Task Export_contains_attempts_after_quiz_attempts_and_is_isolated()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var emailA = UniqueEmail("explain-export-a");
        var emailB = UniqueEmail("explain-export-b");
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, _) = await ApiClient.SignedInAsync(host, email: emailB);
        var userIdA = await UserIdAsync(emailA);
        var (_, lessonId) = await SeedLessonAsync(userIdA, DefaultExplainBackJson);
        var marker = $"exported-explanation-{Guid.NewGuid():N}";

        var saved = await PostAttemptAsync(clientA, tokenA, lessonId, new
        {
            promptId = "e1",
            explanation = marker,
            checkedKeyPointIndexes = new[] { 0, 2 },
        });
        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);
        var savedId = (await ApiClient.ReadJson(saved)).GetProperty("id").GetGuid();

        var exportA = await clientA.GetAsync("/api/v1/account/export", Ct);
        Assert.Equal(HttpStatusCode.OK, exportA.StatusCode);
        var textA = await exportA.Content.ReadAsStringAsync(Ct);
        var quizIndex = textA.IndexOf("\"studyQuizAttempts\"", StringComparison.Ordinal);
        var explainIndex = textA.IndexOf("\"studyExplainBackAttempts\"", StringComparison.Ordinal);
        Assert.True(quizIndex >= 0);
        Assert.True(explainIndex > quizIndex);
        Assert.Contains(marker, textA, StringComparison.Ordinal);

        using var document = JsonDocument.Parse(textA);
        var row = Assert.Single(document.RootElement.GetProperty("studyExplainBackAttempts").EnumerateArray());
        Assert.Equal(
            [
                "checkedCount",
                "checkedKeyPoints",
                "createdAt",
                "explanation",
                "id",
                "keyPointCount",
                "promptId",
                "studyLessonId",
                "userId",
            ],
            row.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal).ToList());
        Assert.Equal(savedId, row.GetProperty("id").GetGuid());
        Assert.Equal(marker, row.GetProperty("explanation").GetString());
        using var checkedPoints = JsonDocument.Parse(row.GetProperty("checkedKeyPoints").GetString()!);
        Assert.Equal(
            [0, 2],
            checkedPoints.RootElement.EnumerateArray().Select(item => item.GetInt32()).ToArray());
        Assert.Equal(2, row.GetProperty("checkedCount").GetInt32());
        Assert.Equal(3, row.GetProperty("keyPointCount").GetInt32());

        var exportB = await clientB.GetAsync("/api/v1/account/export", Ct);
        Assert.Equal(HttpStatusCode.OK, exportB.StatusCode);
        var textB = await exportB.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain(marker, textB, StringComparison.Ordinal);
        Assert.DoesNotContain(savedId.ToString("D"), textB, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Workspace_delete_removes_attempts()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("explain-ws-delete");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var (workspaceId, lessonId) = await SeedLessonAsync(userId, DefaultExplainBackJson);
        var saved = await PostAttemptAsync(client, token, lessonId, new
        {
            promptId = "e1",
            explanation = "It keeps results",
            checkedKeyPointIndexes = new[] { 0 },
        });
        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);

        var deleted = await ApiClient.SendAsync(
            client, HttpMethod.Delete, $"/api/v1/study-workspaces/{workspaceId}", token, null);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await WithUserDbAsync(userId, async db =>
        {
            Assert.Equal(0, await db.StudyExplainBackAttempts.CountAsync(Ct));
            return true;
        });
    }

    [Fact]
    public async Task Delete_all_data_removes_attempts_and_keeps_other_user()
    {
        using var host = factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage());
        var emailA = UniqueEmail("explain-data-a");
        var emailB = UniqueEmail("explain-data-b");
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: emailB);
        var userIdA = await UserIdAsync(emailA);
        var userIdB = await UserIdAsync(emailB);
        var (_, lessonA) = await SeedLessonAsync(userIdA, DefaultExplainBackJson);
        var (_, lessonB) = await SeedLessonAsync(userIdB, DefaultExplainBackJson);
        Assert.Equal(
            HttpStatusCode.Created,
            (await PostAttemptAsync(clientA, tokenA, lessonA, new
            {
                promptId = "e1",
                explanation = "User A explanation",
                checkedKeyPointIndexes = new[] { 0 },
            })).StatusCode);
        Assert.Equal(
            HttpStatusCode.Created,
            (await PostAttemptAsync(clientB, tokenB, lessonB, new
            {
                promptId = "e1",
                explanation = "User B explanation",
                checkedKeyPointIndexes = new[] { 0 },
            })).StatusCode);

        var deleted = await ApiClient.SendAsync(
            clientA, HttpMethod.Delete, "/api/v1/data", tokenA, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await WithUserDbAsync(userIdA, async db =>
        {
            Assert.Equal(0, await db.StudyExplainBackAttempts.CountAsync(Ct));
            return true;
        });
        await WithUserDbAsync(userIdB, async db =>
        {
            Assert.Equal(1, await db.StudyExplainBackAttempts.CountAsync(Ct));
            return true;
        });
    }

    [Fact]
    public async Task Account_delete_removes_attempts_and_keeps_other_user()
    {
        using var host = factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage());
        var emailA = UniqueEmail("explain-account-a");
        var emailB = UniqueEmail("explain-account-b");
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: emailB);
        var userIdA = await UserIdAsync(emailA);
        var userIdB = await UserIdAsync(emailB);
        var (_, lessonA) = await SeedLessonAsync(userIdA, DefaultExplainBackJson);
        var (_, lessonB) = await SeedLessonAsync(userIdB, DefaultExplainBackJson);
        Assert.Equal(
            HttpStatusCode.Created,
            (await PostAttemptAsync(clientA, tokenA, lessonA, new
            {
                promptId = "e1",
                explanation = "User A explanation",
                checkedKeyPointIndexes = new[] { 0 },
            })).StatusCode);
        Assert.Equal(
            HttpStatusCode.Created,
            (await PostAttemptAsync(clientB, tokenB, lessonB, new
            {
                promptId = "e1",
                explanation = "User B explanation",
                checkedKeyPointIndexes = new[] { 0 },
            })).StatusCode);

        var deleted = await ApiClient.SendAsync(
            clientA, HttpMethod.Delete, "/api/v1/account", tokenA, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await WithUserDbAsync(userIdA, async db =>
        {
            Assert.Equal(0, await db.StudyExplainBackAttempts.CountAsync(Ct));
            return true;
        });
        await WithUserDbAsync(userIdB, async db =>
        {
            Assert.Equal(1, await db.StudyExplainBackAttempts.CountAsync(Ct));
            return true;
        });
    }

    private WebApplicationFactory<Program> HostWithClock(TimeProvider clock) =>
        factory.WithConfig().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton(clock)));

    private WebApplicationFactory<Program> HostWithClockAndLogs(TimeProvider clock, CapturingLoggerProvider logs) =>
        factory.WithConfig().WithWebHostBuilder(builder =>
        {
            builder.ConfigureLogging(logging => logging.AddProvider(logs));
            builder.ConfigureTestServices(services => services.AddSingleton(clock));
        });

    private static string UniqueEmail(string prefix) => $"{prefix}-{Guid.NewGuid():N}@example.test";

    private async Task<Guid> UserIdAsync(string email)
    {
        await using var db = factory.CreateDbContext();
        return await db.Users
            .Where(row => row.Email == email)
            .Select(row => row.Id)
            .SingleAsync(Ct);
    }

    private async Task<T> WithUserDbAsync<T>(Guid userId, Func<AppDbContext, Task<T>> action)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = factory.CreateDbContextForUser(userId);
        return await action(db);
    }

    private async Task ExecuteUserDbAsync(Guid userId, Func<AppDbContext, Task> action) =>
        await WithUserDbAsync(userId, async db =>
        {
            await action(db);
            return true;
        });

    private async Task<(Guid WorkspaceId, Guid LessonId)> SeedLessonAsync(Guid userId, string explainBackJson)
    {
        var workspaceId = Guid.NewGuid();
        var lessonId = Guid.NewGuid();
        await ExecuteUserDbAsync(userId, async db =>
        {
            db.StudyWorkspaces.Add(new StudyWorkspace
            {
                Id = workspaceId,
                Topic = "Topic",
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            db.StudyLessons.Add(new StudyLesson
            {
                Id = lessonId,
                StudyWorkspaceId = workspaceId,
                LessonNumber = 1,
                Title = "Lesson",
                ExplainBack = explainBackJson,
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            await db.SaveChangesAsync(Ct);
        });
        return (workspaceId, lessonId);
    }

    private async Task SeedAttemptAsync(
        Guid userId,
        Guid lessonId,
        string promptId,
        DateTimeOffset createdAt,
        string explanation,
        string checkedKeyPoints = "[0]")
    {
        await ExecuteUserDbAsync(userId, async db =>
        {
            db.StudyExplainBackAttempts.Add(new StudyExplainBackAttempt
            {
                Id = Guid.NewGuid(),
                StudyLessonId = lessonId,
                PromptId = promptId,
                Explanation = explanation,
                CheckedKeyPoints = checkedKeyPoints,
                CheckedCount = 1,
                KeyPointCount = 2,
                CreatedAt = createdAt,
            });
            await db.SaveChangesAsync(Ct);
        });
    }

    private static async Task<HttpResponseMessage> PostAttemptAsync(
        HttpClient client,
        string token,
        Guid lessonId,
        object body) =>
        await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/study-lessons/{lessonId}/explain-back-attempts",
            token,
            body);

    private static async Task<JsonElement> GetAttemptsAsync(HttpClient client, Guid lessonId)
    {
        var response = await client.GetAsync($"/api/v1/study-lessons/{lessonId}/explain-back-attempts", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static async Task AssertLessonNotFoundAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("STUDY_LESSON_NOT_FOUND", body.GetProperty("code").GetString());
    }

    private static async Task AssertValidationErrorsAsync(
        HttpResponseMessage response,
        params (string Field, string Message)[] expected)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        var errors = body.GetProperty("errors");
        var fields = errors.EnumerateObject()
            .Select(property => property.Name)
            .Order(StringComparer.Ordinal)
            .ToList();
        Assert.Equal(
            expected.Select(item => item.Field).Order(StringComparer.Ordinal).ToList(),
            fields);
        foreach (var (field, message) in expected)
        {
            Assert.Equal(message, errors.GetProperty(field).EnumerateArray().Single().GetString());
        }
    }

    private sealed record IsolationSnapshot(
        int AiUsageLedger,
        int StudyLearningRecords,
        int ReviewCompletions,
        int LearningPlanItems,
        int StudyExplainBackAttempts,
        DateTimeOffset LessonUpdatedAt,
        DateTimeOffset WorkspaceUpdatedAt);

    private async Task<IsolationSnapshot> SnapshotAsync(Guid userId, Guid lessonId) =>
        await WithUserDbAsync(userId, async db =>
        {
            var lesson = await db.StudyLessons.AsNoTracking().SingleAsync(row => row.Id == lessonId, Ct);
            var workspace = await db.StudyWorkspaces.AsNoTracking()
                .SingleAsync(row => row.Id == lesson.StudyWorkspaceId, Ct);
            return new IsolationSnapshot(
                await db.AiUsageLedger.CountAsync(Ct),
                await db.StudyLearningRecords.CountAsync(Ct),
                await db.ReviewCompletions.CountAsync(Ct),
                await db.LearningPlanItems.CountAsync(Ct),
                await db.StudyExplainBackAttempts.CountAsync(Ct),
                lesson.UpdatedAt,
                workspace.UpdatedAt);
        });
}
