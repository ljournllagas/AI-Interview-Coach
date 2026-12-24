using System.Net;
using System.Text;
using System.Text.Json;
using InterviewCoach.Domain.Drills;
using InterviewCoach.Domain.Glossary;
using InterviewCoach.Domain.PrepBank;
using InterviewCoach.Domain.Progress;
using InterviewCoach.Domain.Study;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Drills;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.Glossary;

[Collection("api-progress")]
public sealed class GlossaryProgressTests(ApiFactory factory) : IAsyncLifetime
{
    private const string BasePath = "/api/v1/glossary-progress";
    private const string Term1 = "ai-llm-mechanics";
    private const string Term2 = "ai-retrieval-search";

    private static readonly DateTimeOffset Base = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM glossary_term_progress;", Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM glossary_term_progress;", Ct);
    }

    [Fact]
    public async Task Signed_out_is_401_and_key_free_no_consent_users_can_read_and_write()
    {
        using var host = factory.WithConfig();
        using var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(BasePath, Ct)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await ApiClient.SendAsync(
                anonymous, HttpMethod.Put, $"{BasePath}/{Term1}", null, new { rating = "got-it", saved = true })).StatusCode);

        var email = UniqueEmail("glossary-noconsent");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);

        var consent = await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/settings/consent", token, null);
        Assert.Equal(HttpStatusCode.NoContent, consent.StatusCode);

        var empty = await client.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        Assert.Equal("no-store", empty.Headers.CacheControl?.ToString());
        Assert.Equal(0, (await ApiClient.ReadJson(empty)).GetArrayLength());

        var saved = await PutJsonAsync(client, $"{BasePath}/{Term1}", token, new { rating = "needs-practice", saved = true });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal("no-store", saved.Headers.CacheControl?.ToString());
        Assert.Equal("needs-practice", (await ApiClient.ReadJson(saved)).GetProperty("rating").GetString());
    }

    [Fact]
    public async Task Get_and_put_validation_order_body_errors_and_unknown_terms()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("glossary-validate");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);

        var queried = await client.GetAsync($"{BasePath}?termId=ignored&foo=bar", Ct);
        Assert.Equal(HttpStatusCode.OK, queried.StatusCode);
        Assert.Equal(0, (await ApiClient.ReadJson(queried)).GetArrayLength());

        await AssertProblemAsync(
            await PutJsonAsync(client, $"{BasePath}/unknown-term", token, new { rating = "bad", saved = true }),
            HttpStatusCode.NotFound,
            "GLOSSARY_TERM_NOT_FOUND",
            "Glossary term not found.");
        await AssertProblemAsync(
            await PutJsonAsync(client, $"{BasePath}/stale-old-term", token, new { rating = "got-it", saved = false }),
            HttpStatusCode.NotFound,
            "GLOSSARY_TERM_NOT_FOUND",
            "Glossary term not found.");
        await AssertProblemAsync(
            await PutJsonAsync(client, $"{BasePath}/%20", token, new { rating = "got-it", saved = false }),
            HttpStatusCode.NotFound,
            "GLOSSARY_TERM_NOT_FOUND",
            "Glossary term not found.");
        await AssertProblemAsync(
            await PutJsonAsync(client, $"{BasePath}/%20%20%20", token, new { rating = "got-it", saved = false }),
            HttpStatusCode.NotFound,
            "GLOSSARY_TERM_NOT_FOUND",
            "Glossary term not found.");

        await AssertValidationErrorsAsync(
            await PutJsonAsync(client, $"{BasePath}/{Term1}", token, new { rating = "bad", saved = true }),
            ("rating", "Choose a glossary rating."));
        await AssertValidationErrorsAsync(
            await PutJsonAsync(client, $"{BasePath}/{Term1}", token, new { rating = "Got-it", saved = true }),
            ("rating", "Choose a glossary rating."));
        await AssertValidationErrorsAsync(
            await PutJsonAsync(client, $"{BasePath}/{Term1}", token, new { rating = "solid", saved = (bool?)null }),
            ("rating", "Choose a glossary rating."));

        var nullBody = await PutRawAsync(client, $"{BasePath}/{Term1}", token, new StringContent("null", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.OK, nullBody.StatusCode);
        var nullView = await ApiClient.ReadJson(nullBody);
        Assert.Equal(Term1, nullView.GetProperty("termId").GetString());
        Assert.Equal(JsonValueKind.Null, nullView.GetProperty("rating").ValueKind);
        Assert.Equal(JsonValueKind.Null, nullView.GetProperty("ratedAt").ValueKind);
        Assert.False(nullView.GetProperty("saved").GetBoolean());
        Assert.Equal(Base, nullView.GetProperty("updatedAt").GetDateTimeOffset());

        var padded = await PutJsonAsync(
            client,
            $"{BasePath}/%20{Term1}%20",
            token,
            new { rating = " needs-practice ", saved = true });
        Assert.Equal(HttpStatusCode.OK, padded.StatusCode);
        var paddedView = await ApiClient.ReadJson(padded);
        Assert.Equal(Term1, paddedView.GetProperty("termId").GetString());
        Assert.Equal("needs-practice", paddedView.GetProperty("rating").GetString());
        Assert.True(paddedView.GetProperty("saved").GetBoolean());

        foreach (var content in new[]
                 {
                     "{not-json",
                     "[]",
                     "\"text\"",
                     "5",
                 })
        {
            var malformed = await PutRawAsync(client, $"{BasePath}/{Term2}", token, new StringContent(content, Encoding.UTF8, "application/json"));
            Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        }

        var missingRoute = await PutRawAsync(
            client,
            $"{BasePath}/",
            token,
            new StringContent("{\"rating\":null,\"saved\":false}", Encoding.UTF8, "application/json"));
        Assert.Contains(missingRoute.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
        var missingRouteBody = await missingRoute.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain("GLOSSARY_TERM_NOT_FOUND", missingRouteBody, StringComparison.Ordinal);

        var noToken = await PutRawAsync(
            client,
            $"{BasePath}/{Term2}",
            null,
            new StringContent("{\"rating\":\"got-it\",\"saved\":true}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);

        var delete = await ApiClient.SendAsync(client, HttpMethod.Delete, $"{BasePath}/{Term1}", token, null);
        Assert.Contains(delete.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });

        Assert.Equal(1, await WithUserDbAsync(userId, db => db.GlossaryTermProgresses.CountAsync(Ct)));
    }

    [Fact]
    public async Task Rating_saved_timestamps_replay_and_clear_semantics()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("glossary-rated");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var path = $"{BasePath}/{Term1}";

        var created = await PutJsonAsync(client, path, token, new { rating = "needs-practice", saved = false });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var createdView = await ApiClient.ReadJson(created);
        Assert.Equal(Term1, createdView.GetProperty("termId").GetString());
        Assert.Equal("needs-practice", createdView.GetProperty("rating").GetString());
        Assert.Equal(Base, createdView.GetProperty("ratedAt").GetDateTimeOffset());
        Assert.False(createdView.GetProperty("saved").GetBoolean());
        Assert.Equal(Base, createdView.GetProperty("updatedAt").GetDateTimeOffset());

        clock.Now = Base.AddHours(1);
        var replay = await PutJsonAsync(client, path, token, new { rating = "needs-practice", saved = false });
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        var replayView = await ApiClient.ReadJson(replay);
        Assert.Equal(Base, replayView.GetProperty("ratedAt").GetDateTimeOffset());
        Assert.Equal(Base, replayView.GetProperty("updatedAt").GetDateTimeOffset());
        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.GlossaryTermProgresses.SingleAsync(Ct);
            Assert.Equal(Base, row.UpdatedAt);
            Assert.Equal(Base, row.RatedAt);
            return true;
        });

        clock.Now = Base.AddHours(2);
        var savedToggle = await PutJsonAsync(client, path, token, new { rating = "needs-practice", saved = true });
        Assert.Equal(HttpStatusCode.OK, savedToggle.StatusCode);
        var savedView = await ApiClient.ReadJson(savedToggle);
        Assert.Equal(Base, savedView.GetProperty("ratedAt").GetDateTimeOffset());
        Assert.Equal(clock.Now, savedView.GetProperty("updatedAt").GetDateTimeOffset());
        Assert.True(savedView.GetProperty("saved").GetBoolean());

        clock.Now = Base.AddHours(3);
        var bookmarkOnly = await PutJsonAsync(client, $"{BasePath}/{Term2}", token, new { rating = (string?)null, saved = true });
        Assert.Equal(HttpStatusCode.OK, bookmarkOnly.StatusCode);
        var bookmarkView = await ApiClient.ReadJson(bookmarkOnly);
        Assert.Equal(JsonValueKind.Null, bookmarkView.GetProperty("rating").ValueKind);
        Assert.Equal(JsonValueKind.Null, bookmarkView.GetProperty("ratedAt").ValueKind);
        Assert.True(bookmarkView.GetProperty("saved").GetBoolean());

        clock.Now = Base.AddHours(4);
        var changed = await PutJsonAsync(client, path, token, new { rating = "got-it", saved = true });
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var changedView = await ApiClient.ReadJson(changed);
        Assert.Equal(clock.Now, changedView.GetProperty("ratedAt").GetDateTimeOffset());

        clock.Now = Base.AddHours(5);
        var sameRating = await PutJsonAsync(client, path, token, new { rating = "got-it", saved = false });
        Assert.Equal(HttpStatusCode.OK, sameRating.StatusCode);
        var sameView = await ApiClient.ReadJson(sameRating);
        Assert.Equal(Base.AddHours(4), sameView.GetProperty("ratedAt").GetDateTimeOffset());

        clock.Now = Base.AddHours(6);
        var cleared = await PutJsonAsync(client, path, token, new { rating = (string?)null, saved = true });
        Assert.Equal(HttpStatusCode.OK, cleared.StatusCode);
        var clearedView = await ApiClient.ReadJson(cleared);
        Assert.Equal(JsonValueKind.Null, clearedView.GetProperty("rating").ValueKind);
        Assert.Equal(JsonValueKind.Null, clearedView.GetProperty("ratedAt").ValueKind);
        Assert.True(clearedView.GetProperty("saved").GetBoolean());

        clock.Now = Base.AddHours(7);
        var allCleared = await PutJsonAsync(client, path, token, new { rating = (string?)null, saved = (bool?)null });
        Assert.Equal(HttpStatusCode.OK, allCleared.StatusCode);
        var allClearedView = await ApiClient.ReadJson(allCleared);
        Assert.Equal(JsonValueKind.Null, allClearedView.GetProperty("rating").ValueKind);
        Assert.False(allClearedView.GetProperty("saved").GetBoolean());
        Assert.Equal(clock.Now, allClearedView.GetProperty("updatedAt").GetDateTimeOffset());

        clock.Now = Base.AddHours(8);
        var clearedReplay = await PutJsonAsync(client, path, token, new { rating = (string?)null, saved = false });
        Assert.Equal(HttpStatusCode.OK, clearedReplay.StatusCode);
        Assert.Equal(
            Base.AddHours(7),
            (await ApiClient.ReadJson(clearedReplay)).GetProperty("updatedAt").GetDateTimeOffset());
        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.GlossaryTermProgresses.SingleAsync(item => item.TermId == Term1, Ct);
            Assert.Null(row.Rating);
            Assert.Null(row.RatedAt);
            Assert.False(row.Saved);
            Assert.Equal(Base.AddHours(7), row.UpdatedAt);
            return true;
        });
    }

    [Fact]
    public async Task Concurrent_first_puts_both_succeed_and_leave_one_row()
    {
        using var host = factory.WithConfig();
        var email = UniqueEmail("glossary-race");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var path = $"{BasePath}/{Term1}";

        var responses = await Task.WhenAll(
            ApiClient.SendAsync(client, HttpMethod.Put, path, token, new { rating = "needs-practice", saved = true }),
            ApiClient.SendAsync(client, HttpMethod.Put, path, token, new { rating = "got-it", saved = false }));
        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var view = await ApiClient.ReadJson(response);
            Assert.Equal(Term1, view.GetProperty("termId").GetString());
            Assert.Contains(view.GetProperty("rating").GetString(), new[] { "needs-practice", "got-it" });
        }

        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.GlossaryTermProgresses.SingleAsync(Ct);
            Assert.Equal(Term1, row.TermId);
            Assert.Contains(row.Rating, new[] { "needs-practice", "got-it" });
            Assert.NotNull(row.RatedAt);
            return true;
        });
    }

    [Fact]
    public async Task Users_are_isolated_and_get_lists_stale_rows_while_put_rejects_them()
    {
        using var host = factory.WithConfig();
        var emailA = UniqueEmail("glossary-iso-a");
        var emailB = UniqueEmail("glossary-iso-b");
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: emailB);
        var userIdA = await UserIdAsync(emailA);

        Assert.Equal(
            HttpStatusCode.OK,
            (await PutJsonAsync(clientA, $"{BasePath}/{Term2}", tokenA, new { rating = "needs-practice", saved = true })).StatusCode);
        Assert.Equal(0, (await ApiClient.ReadJson(await clientB.GetAsync(BasePath, Ct))).GetArrayLength());
        Assert.Equal(
            HttpStatusCode.OK,
            (await PutJsonAsync(clientB, $"{BasePath}/{Term1}", tokenB, new { rating = "got-it", saved = false })).StatusCode);

        var listA = await ApiClient.ReadJson(await clientA.GetAsync(BasePath, Ct));
        var listB = await ApiClient.ReadJson(await clientB.GetAsync(BasePath, Ct));
        var rowA = Assert.Single(listA.EnumerateArray());
        Assert.Equal(Term2, rowA.GetProperty("termId").GetString());
        Assert.Equal("needs-practice", rowA.GetProperty("rating").GetString());
        var rowB = Assert.Single(listB.EnumerateArray());
        Assert.Equal(Term1, rowB.GetProperty("termId").GetString());
        Assert.Equal("got-it", rowB.GetProperty("rating").GetString());

        await WithUserDbAsync(userIdA, async db =>
        {
            db.GlossaryTermProgresses.Add(new GlossaryTermProgress
            {
                Id = Guid.NewGuid(),
                TermId = "aa-stale-term",
                Saved = true,
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            db.GlossaryTermProgresses.Add(new GlossaryTermProgress
            {
                Id = Guid.NewGuid(),
                TermId = "zz-stale-term",
                Saved = false,
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            await db.SaveChangesAsync(Ct);
            return true;
        });

        var ordered = await ApiClient.ReadJson(await clientA.GetAsync(BasePath, Ct));
        Assert.Equal(
            ["aa-stale-term", Term2, "zz-stale-term"],
            ordered.EnumerateArray().Select(row => row.GetProperty("termId").GetString()).ToList());

        await AssertProblemAsync(
            await PutJsonAsync(clientA, $"{BasePath}/aa-stale-term", tokenA, new { rating = "got-it", saved = true }),
            HttpStatusCode.NotFound,
            "GLOSSARY_TERM_NOT_FOUND",
            "Glossary term not found.");
    }

    [Fact]
    public async Task Put_writes_only_glossary_progress_and_keeps_catalog_and_other_data_unchanged()
    {
        using var host = factory.WithConfig();
        var email = UniqueEmail("glossary-isolated");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);

        var catalogBefore = await (await client.GetAsync("/api/v1/glossary", Ct)).Content.ReadAsStringAsync(Ct);
        var before = await SnapshotAsync(userId);
        var response = await PutJsonAsync(
            client,
            $"{BasePath}/{Term1}",
            token,
            new { rating = "needs-practice", saved = true });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var after = await SnapshotAsync(userId);
        var catalogAfter = await (await client.GetAsync("/api/v1/glossary", Ct)).Content.ReadAsStringAsync(Ct);

        Assert.Equal(before with { GlossaryTermProgress = 1 }, after);
        Assert.Equal(catalogBefore, catalogAfter);
        await WithUserDbAsync(userId, async db =>
        {
            var settings = await db.AppSettings.SingleAsync(Ct);
            Assert.Null(settings.AiConsentAt);
            Assert.Null(settings.AiConsentVersion);
            return true;
        });
    }

    [Fact]
    public async Task Export_returns_raw_glossary_rows_ordered_after_prep_bank_and_isolated()
    {
        using var host = factory.WithConfig();
        var emailA = UniqueEmail("glossary-export-a");
        var emailB = UniqueEmail("glossary-export-b");
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: emailB);
        const string termB = "ai-model-selection-cost";

        Assert.Equal(
            HttpStatusCode.OK,
            (await PutJsonAsync(clientA, $"{BasePath}/{Term2}", tokenA, new { rating = "needs-practice", saved = true })).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await PutJsonAsync(clientA, $"{BasePath}/{Term1}", tokenA, new { rating = (string?)null, saved = true })).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await PutJsonAsync(clientB, $"{BasePath}/{termB}", tokenB, new { rating = "got-it", saved = false })).StatusCode);

        var exportResponse = await clientA.GetAsync("/api/v1/account/export", Ct);
        Assert.Equal(HttpStatusCode.OK, exportResponse.StatusCode);
        var exportText = await exportResponse.Content.ReadAsStringAsync(Ct);
        using var document = JsonDocument.Parse(exportText);
        var propertyNames = document.RootElement.EnumerateObject().Select(property => property.Name).ToList();
        var prepBankIndex = propertyNames.IndexOf("prepBankProgress");
        var glossaryIndex = propertyNames.IndexOf("glossaryTermProgress");
        var answerCoachIndex = propertyNames.IndexOf("answerCoachEvaluations");
        var reviewIndex = propertyNames.IndexOf("reviewCompletions");
        Assert.True(prepBankIndex >= 0);
        Assert.Equal(prepBankIndex + 1, glossaryIndex);
        Assert.Equal(glossaryIndex + 1, answerCoachIndex);
        Assert.Equal(answerCoachIndex + 1, reviewIndex);

        var rows = document.RootElement.GetProperty("glossaryTermProgress").EnumerateArray().ToList();
        Assert.Equal(2, rows.Count);
        Assert.Equal(
            [Term1, Term2],
            rows.Select(row => row.GetProperty("termId").GetString()).ToList());
        Assert.Equal(
            ["createdAt", "id", "ratedAt", "rating", "saved", "termId", "updatedAt", "userId"],
            rows[1].EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal).ToList());
        Assert.Equal(JsonValueKind.Null, rows[0].GetProperty("rating").ValueKind);
        Assert.Equal(JsonValueKind.Null, rows[0].GetProperty("ratedAt").ValueKind);
        Assert.True(rows[0].GetProperty("saved").GetBoolean());
        Assert.Equal("needs-practice", rows[1].GetProperty("rating").GetString());
        Assert.Equal(JsonValueKind.String, rows[1].GetProperty("ratedAt").ValueKind);
        Assert.True(rows[1].GetProperty("saved").GetBoolean());
        Assert.NotEqual(Guid.Empty, rows[0].GetProperty("id").GetGuid());
        Assert.NotEqual(Guid.Empty, rows[0].GetProperty("userId").GetGuid());
        Assert.DoesNotContain(termB, exportText, StringComparison.Ordinal);

        var exportBText = await (await clientB.GetAsync("/api/v1/account/export", Ct)).Content.ReadAsStringAsync(Ct);
        using var documentB = JsonDocument.Parse(exportBText);
        var rowsB = documentB.RootElement.GetProperty("glossaryTermProgress").EnumerateArray().ToList();
        var rowB = Assert.Single(rowsB);
        Assert.Equal(termB, rowB.GetProperty("termId").GetString());
        Assert.Equal("got-it", rowB.GetProperty("rating").GetString());
        Assert.DoesNotContain(Term1, exportBText, StringComparison.Ordinal);
        Assert.DoesNotContain(Term2, exportBText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Account_delete_removes_glossary_progress_and_preserves_other_user()
    {
        using var host = factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage());
        var emailA = UniqueEmail("glossary-account-a");
        var emailB = UniqueEmail("glossary-account-b");
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: emailB);
        var userIdA = await UserIdAsync(emailA);
        var userIdB = await UserIdAsync(emailB);

        Assert.Equal(
            HttpStatusCode.OK,
            (await PutJsonAsync(clientA, $"{BasePath}/{Term1}", tokenA, new { rating = "needs-practice", saved = true })).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await PutJsonAsync(clientB, $"{BasePath}/{Term2}", tokenB, new { rating = "got-it", saved = false })).StatusCode);

        var deletion = await ApiClient.SendAsync(clientA, HttpMethod.Delete, "/api/v1/account", tokenA, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deletion.StatusCode);

        await using (var db = factory.CreateDbContext())
        {
            var remainingA = await db.Database
                .SqlQuery<Guid>($"SELECT id FROM glossary_term_progress WHERE user_id = {userIdA}")
                .ToListAsync(Ct);
            Assert.Empty(remainingA);
            var remainingB = await db.Database
                .SqlQuery<Guid>($"SELECT id FROM glossary_term_progress WHERE user_id = {userIdB}")
                .ToListAsync(Ct);
            Assert.Single(remainingB);
        }

        Assert.Equal(0, await WithUserDbAsync(userIdA, db => db.GlossaryTermProgresses.CountAsync(Ct)));
        Assert.Equal(1, await WithUserDbAsync(userIdB, db => db.GlossaryTermProgresses.CountAsync(Ct)));
    }

    private sealed record TableCounts(
        int GlossaryTermProgress,
        int ReviewCompletions,
        int SkillAssessments,
        int LearningPlanItems,
        int InterviewDrillProgress,
        int PrepBankProgress,
        int StudyWorkspaces,
        int StudyLessons,
        int StudyQuizAttempts,
        int CodingAttempts,
        int AiUsageLedger,
        int AuditEvents,
        int AppSettings,
        int Users,
        int UserGeminiApiKeys);

    private async Task<TableCounts> SnapshotAsync(Guid userId) =>
        await WithUserDbAsync(userId, async db => new TableCounts(
            await db.GlossaryTermProgresses.CountAsync(Ct),
            await db.ReviewCompletions.CountAsync(Ct),
            await db.SkillAssessments.CountAsync(Ct),
            await db.LearningPlanItems.CountAsync(Ct),
            await db.InterviewDrillProgress.CountAsync(Ct),
            await db.PrepBankProgress.CountAsync(Ct),
            await db.StudyWorkspaces.CountAsync(Ct),
            await db.StudyLessons.CountAsync(Ct),
            await db.StudyQuizAttempts.CountAsync(Ct),
            await db.CodingAttempts.CountAsync(Ct),
            await db.AiUsageLedger.CountAsync(Ct),
            await db.AuditEvents.CountAsync(Ct),
            await db.AppSettings.CountAsync(Ct),
            await db.Users.CountAsync(Ct),
            await db.UserGeminiApiKeys.CountAsync(Ct)));

    private static string UniqueEmail(string prefix) => $"{prefix}-{Guid.NewGuid():N}@example.test";

    private WebApplicationFactory<Program> HostWithClock(TimeProvider clock) =>
        factory.WithConfig().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton(clock)));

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

    private static async Task<HttpResponseMessage> PutJsonAsync(
        HttpClient client,
        string path,
        string? token,
        object body) =>
        await ApiClient.SendAsync(client, HttpMethod.Put, path, token, body);

    private static async Task<HttpResponseMessage> PutRawAsync(
        HttpClient client,
        string path,
        string? token,
        HttpContent content)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, path) { Content = content };
        if (token is not null)
        {
            request.Headers.Add("X-CSRF-TOKEN", token);
        }

        return await client.SendAsync(request, Ct);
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

    private static async Task AssertProblemAsync(
        HttpResponseMessage response,
        HttpStatusCode status,
        string code,
        string detail)
    {
        Assert.Equal(status, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal(code, body.GetProperty("code").GetString());
        Assert.Equal(detail, body.GetProperty("detail").GetString());
    }
}
