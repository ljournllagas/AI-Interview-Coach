using System.Net;
using System.Text.Json;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.Drills;

[Collection("api-progress")]
public sealed class InterviewDrillDraftTests(ApiFactory factory) : IAsyncLifetime
{
    private const string BasePath = "/api/v1/interview-drill-progress";
    private const string DraftsPath = BasePath + "/drafts";
    private const string DrillPath = BasePath + "/ai-engineer/ai-rag-retrieval-quality";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM interview_drill_drafts;", Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM interview_drill_progress;", Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM interview_drill_drafts;", Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM interview_drill_progress;", Ct);
    }

    [Fact]
    public async Task Draft_saves_trimmed_updates_and_clears_with_clock_timestamps()
    {
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 24, 10, 0, 0, TimeSpan.Zero));
        using var host = HostWithClock(clock);
        var email = UniqueEmail("drill-drafts");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);

        var empty = await client.GetAsync(DraftsPath, Ct);
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        Assert.Equal(0, (await ApiClient.ReadJson(empty)).GetArrayLength());

        var createdAt = clock.Now;
        var created = await ApiClient.SendAsync(
            client, HttpMethod.Put, $"{DrillPath}/draft", token, new { answerDraft = "  Check retrieval first.  " });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var createdView = await ApiClient.ReadJson(created);
        Assert.Equal("ai-engineer", createdView.GetProperty("profileKey").GetString());
        Assert.Equal("ai-rag-retrieval-quality", createdView.GetProperty("drillId").GetString());
        Assert.Equal("Check retrieval first.", createdView.GetProperty("answerDraft").GetString());
        Assert.Equal(createdAt, createdView.GetProperty("updatedAt").GetDateTimeOffset());

        clock.Now = clock.Now.AddMinutes(3);
        var updated = await ApiClient.SendAsync(
            client, HttpMethod.Put, $"{DrillPath}/draft", token, new { answerDraft = "Check retrieval, then generation." });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(clock.Now, (await ApiClient.ReadJson(updated)).GetProperty("updatedAt").GetDateTimeOffset());

        var listed = await ApiClient.ReadJson(await client.GetAsync(DraftsPath, Ct));
        Assert.Equal(1, listed.GetArrayLength());
        Assert.Equal("Check retrieval, then generation.", listed[0].GetProperty("answerDraft").GetString());

        var userId = await UserIdAsync(email);
        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.InterviewDrillDrafts.SingleAsync(Ct);
            Assert.Equal(createdAt, row.CreatedAt);
            Assert.Equal(clock.Now, row.UpdatedAt);
            return true;
        });

        var cleared = await ApiClient.SendAsync(client, HttpMethod.Put, $"{DrillPath}/draft", token, new { answerDraft = "   " });
        Assert.Equal(HttpStatusCode.OK, cleared.StatusCode);
        var clearedView = await ApiClient.ReadJson(cleared);
        Assert.Equal(JsonValueKind.Null, clearedView.GetProperty("answerDraft").ValueKind);
        Assert.Equal(JsonValueKind.Null, clearedView.GetProperty("updatedAt").ValueKind);
        Assert.Equal(0, await WithUserDbAsync(userId, db => db.InterviewDrillDrafts.CountAsync(Ct)));

        var clearedAgain = await ApiClient.SendAsync(client, HttpMethod.Put, $"{DrillPath}/draft", token, new { });
        Assert.Equal(HttpStatusCode.OK, clearedAgain.StatusCode);
    }

    [Fact]
    public async Task Saving_a_draft_leaves_the_rating_row_and_its_time_unchanged()
    {
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 24, 10, 0, 0, TimeSpan.Zero));
        using var host = HostWithClock(clock);
        var email = UniqueEmail("drill-drafts-rating");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);

        Assert.Equal(
            HttpStatusCode.OK,
            (await ApiClient.SendAsync(client, HttpMethod.Put, DrillPath, token, new { rating = "solid" })).StatusCode);
        var ratedAt = clock.Now;

        clock.Now = clock.Now.AddHours(2);
        Assert.Equal(
            HttpStatusCode.OK,
            (await ApiClient.SendAsync(client, HttpMethod.Put, $"{DrillPath}/draft", token, new { answerDraft = "Second try." })).StatusCode);

        var progress = await ApiClient.ReadJson(await client.GetAsync(BasePath, Ct));
        Assert.Equal(1, progress.GetArrayLength());
        Assert.Equal("solid", progress[0].GetProperty("rating").GetString());
        Assert.Equal(ratedAt, progress[0].GetProperty("updatedAt").GetDateTimeOffset());

        // A rating reset clears ratings only; the written draft stays.
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await ApiClient.SendAsync(client, HttpMethod.Delete, $"{BasePath}/ai-engineer", token, null)).StatusCode);
        var drafts = await ApiClient.ReadJson(await client.GetAsync(DraftsPath, Ct));
        Assert.Equal(1, drafts.GetArrayLength());
    }

    [Fact]
    public async Task Draft_validation_order_and_limits()
    {
        using var host = factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host, email: UniqueEmail("drill-drafts-validate"));

        var unknownProfile = await ApiClient.SendAsync(
            client, HttpMethod.Put, $"{BasePath}/unknown-profile/ai-rag-retrieval-quality/draft", token, new { answerDraft = "x" });
        Assert.Equal(HttpStatusCode.NotFound, unknownProfile.StatusCode);
        Assert.Equal("CAREER_PROFILE_NOT_FOUND", (await ApiClient.ReadJson(unknownProfile)).GetProperty("code").GetString());

        await AssertValidationAsync(
            await ApiClient.SendAsync(
                client, HttpMethod.Put, $"{BasePath}/ai-engineer/unknown-drill/draft", token, new { answerDraft = "x" }),
            "drillId",
            "Choose an interview drill.");

        await AssertValidationAsync(
            await ApiClient.SendAsync(
                client, HttpMethod.Put, $"{DrillPath}/draft", token, new { answerDraft = new string('a', 2001) }),
            "answerDraft",
            "Keep your draft answer to 2000 characters or fewer.");

        var atLimit = await ApiClient.SendAsync(
            client, HttpMethod.Put, $"{DrillPath}/draft", token, new { answerDraft = new string('a', 2000) });
        Assert.Equal(HttpStatusCode.OK, atLimit.StatusCode);
    }

    [Fact]
    public async Task Draft_routes_need_sign_in_and_antiforgery()
    {
        using var host = factory.WithConfig();
        using var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(DraftsPath, Ct)).StatusCode);

        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("drill-drafts-csrf"));
        var withoutToken = await ApiClient.SendAsync(
            client, HttpMethod.Put, $"{DrillPath}/draft", null, new { answerDraft = "x" });
        Assert.Equal(HttpStatusCode.BadRequest, withoutToken.StatusCode);
    }

    [Fact]
    public async Task Drafts_are_isolated_exported_and_deleted_with_the_users_data()
    {
        using var host = factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage());
        var emailA = UniqueEmail("drill-drafts-a");
        var emailB = UniqueEmail("drill-drafts-b");
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: emailB);

        Assert.Equal(
            HttpStatusCode.OK,
            (await ApiClient.SendAsync(clientA, HttpMethod.Put, $"{DrillPath}/draft", tokenA, new { answerDraft = "Draft from A." })).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await ApiClient.SendAsync(
                clientB, HttpMethod.Put, $"{BasePath}/engineering-manager/em-delivery-risk/draft", tokenB, new { answerDraft = "Draft from B." })).StatusCode);

        var listedA = await ApiClient.ReadJson(await clientA.GetAsync(DraftsPath, Ct));
        Assert.Equal(1, listedA.GetArrayLength());
        Assert.Equal("Draft from A.", listedA[0].GetProperty("answerDraft").GetString());

        var exportAText = await (await clientA.GetAsync("/api/v1/account/export", Ct)).Content.ReadAsStringAsync(Ct);
        var rowsA = JsonDocument.Parse(exportAText).RootElement.GetProperty("interviewDrillDrafts");
        Assert.Equal(1, rowsA.GetArrayLength());
        Assert.Equal("Draft from A.", rowsA[0].GetProperty("answerDraft").GetString());
        Assert.DoesNotContain("Draft from B.", exportAText, StringComparison.Ordinal);

        var userAId = await UserIdAsync(emailA);
        var userBId = await UserIdAsync(emailB);
        var deleted = await ApiClient.SendAsync(clientA, HttpMethod.Delete, "/api/v1/data", tokenA, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(0, await WithUserDbAsync(userAId, db => db.InterviewDrillDrafts.CountAsync(Ct)));
        Assert.Equal(1, await WithUserDbAsync(userBId, db => db.InterviewDrillDrafts.CountAsync(Ct)));

        var accountDeleted = await ApiClient.SendAsync(clientB, HttpMethod.Delete, "/api/v1/account", tokenB, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, accountDeleted.StatusCode);
        Assert.Equal(0, await WithUserDbAsync(userBId, db => db.InterviewDrillDrafts.CountAsync(Ct)));
    }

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

    private static async Task AssertValidationAsync(HttpResponseMessage response, string field, string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        var messages = body.GetProperty("errors").GetProperty(field)
            .EnumerateArray()
            .Select(item => item.GetString() ?? "")
            .ToList();
        Assert.Contains(message, messages);
    }
}
