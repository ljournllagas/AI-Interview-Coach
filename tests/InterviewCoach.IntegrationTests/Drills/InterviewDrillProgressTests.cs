using System.Net;
using System.Text;
using System.Text.Json;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.Drills;

[Collection("api-progress")]
public sealed class InterviewDrillProgressTests(ApiFactory factory) : IAsyncLifetime
{
    private const string BasePath = "/api/v1/interview-drill-progress";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM interview_drill_progress;", Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM interview_drill_progress;", Ct);
    }

    [Fact]
    public async Task Get_empty_returns_empty_array_and_put_upserts_rating_with_clock_timestamps()
    {
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 21, 10, 0, 0, TimeSpan.Zero));
        using var host = HostWithClock(clock);
        var email = UniqueEmail("drills");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);

        var empty = await client.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        Assert.Equal(0, (await ApiClient.ReadJson(empty)).GetArrayLength());

        var createdAt = clock.Now;
        var created = await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            $"{BasePath}/ai-engineer/ai-rag-retrieval-quality",
            token,
            new { rating = "solid" });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var createdView = await ApiClient.ReadJson(created);
        Assert.Equal("ai-engineer", createdView.GetProperty("profileKey").GetString());
        Assert.Equal("ai-rag-retrieval-quality", createdView.GetProperty("drillId").GetString());
        Assert.Equal("ai.retrieval-search", createdView.GetProperty("competencyKey").GetString());
        Assert.Equal("solid", createdView.GetProperty("rating").GetString());
        Assert.Equal(createdAt, createdView.GetProperty("updatedAt").GetDateTimeOffset());

        clock.Now = clock.Now.AddMinutes(5);
        var updated = await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            $"{BasePath}/ai-engineer/ai-rag-retrieval-quality",
            token,
            new { rating = "needs-practice" });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var updatedView = await ApiClient.ReadJson(updated);
        Assert.Equal("needs-practice", updatedView.GetProperty("rating").GetString());
        Assert.Equal(clock.Now, updatedView.GetProperty("updatedAt").GetDateTimeOffset());

        var userId = await UserIdAsync(email);
        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.InterviewDrillProgress.SingleAsync(Ct);
            Assert.Equal(createdAt, row.CreatedAt);
            Assert.Equal(clock.Now, row.UpdatedAt);
            Assert.Equal("needs-practice", row.Rating);
            Assert.Equal("ai.retrieval-search", row.CompetencyKey);
            return true;
        });

        var trimmed = await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            $"{BasePath}/ai-engineer/ai-rag-retrieval-quality",
            token,
            new { rating = " solid " });
        Assert.Equal(HttpStatusCode.OK, trimmed.StatusCode);
        Assert.Equal("solid", (await ApiClient.ReadJson(trimmed)).GetProperty("rating").GetString());

        var uppercase = await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            $"{BasePath}/ai-engineer/ai-rag-retrieval-quality",
            token,
            new { rating = "Solid" });
        await AssertValidationAsync(uppercase, "rating", "Choose a rating.");
    }

    [Fact]
    public async Task Raw_body_shapes_reach_service_validation_or_framework_binding_errors()
    {
        using var host = factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host, email: UniqueEmail("drills-body"));
        var path = $"{BasePath}/ai-engineer/ai-rag-retrieval-quality";

        var nullBody = await PutRawAsync(
            client, path, token, new StringContent("null", Encoding.UTF8, "application/json"));
        await AssertValidationAsync(nullBody, "rating", "Choose a rating.");

        var malformed = await PutRawAsync(
            client, path, token, new StringContent("{not-json", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);

        var empty = await PutRawAsync(
            client, path, token, new StringContent("", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);

        var nonString = await PutRawAsync(
            client, path, token, new StringContent("{\"rating\": 5}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, nonString.StatusCode);
    }

    [Fact]
    public async Task Get_orders_rows_by_profile_then_drill_id_ordinally()
    {
        using var host = factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host, email: UniqueEmail("drills-order"));
        foreach (var (profileKey, drillId) in new[]
                 {
                     ("dotnet-backend-engineer", "dotnet-idempotent-payment"),
                     ("ai-engineer", "ai-rag-retrieval-quality"),
                     ("ai-engineer", "ai-eval-release-decision"),
                     ("cloud-solutions-architect", "cloud-cost-spike"),
                 })
        {
            var response = await ApiClient.SendAsync(
                client, HttpMethod.Put, $"{BasePath}/{profileKey}/{drillId}", token, new { rating = "solid" });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var list = await client.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var ordered = (await ApiClient.ReadJson(list)).EnumerateArray()
            .Select(row => $"{row.GetProperty("profileKey").GetString()}|{row.GetProperty("drillId").GetString()}")
            .ToList();
        Assert.Equal(
            [
                "ai-engineer|ai-eval-release-decision",
                "ai-engineer|ai-rag-retrieval-quality",
                "cloud-solutions-architect|cloud-cost-spike",
                "dotnet-backend-engineer|dotnet-idempotent-payment",
            ],
            ordered);
    }

    [Fact]
    public async Task Validation_order_and_error_codes_for_profile_drill_and_rating()
    {
        using var host = factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host, email: UniqueEmail("drills-validate"));

        await AssertProblemAsync(
            await ApiClient.SendAsync(
                client, HttpMethod.Put, $"{BasePath}/unknown-profile/ai-rag-retrieval-quality", token, new { rating = "solid" }),
            HttpStatusCode.NotFound,
            "CAREER_PROFILE_NOT_FOUND",
            "Career Profile not found.");
        await AssertProblemAsync(
            await ApiClient.SendAsync(
                client, HttpMethod.Put, $"{BasePath}/unknown-profile/ai-rag-retrieval-quality", token, new { }),
            HttpStatusCode.NotFound,
            "CAREER_PROFILE_NOT_FOUND",
            "Career Profile not found.");

        await AssertValidationAsync(
            await ApiClient.SendAsync(
                client, HttpMethod.Put, $"{BasePath}/ai-engineer/unknown-drill", token, new { rating = "solid" }),
            "drillId",
            "Choose an interview drill.");

        foreach (var body in new object[] { new { }, new { rating = "  " }, new { rating = "Solid" }, new { rating = "amazing" } })
        {
            await AssertValidationAsync(
                await ApiClient.SendAsync(
                    client, HttpMethod.Put, $"{BasePath}/ai-engineer/ai-rag-retrieval-quality", token, body),
                "rating",
                "Choose a rating.");
        }

        var empty = await client.GetAsync(BasePath, Ct);
        Assert.Equal(0, (await ApiClient.ReadJson(empty)).GetArrayLength());
    }

    [Fact]
    public async Task Concurrent_duplicate_inserts_both_return_ok_and_leave_one_row()
    {
        using var host = factory.WithConfig();
        var email = UniqueEmail("drills-race");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var path = $"{BasePath}/ai-engineer/ai-rag-retrieval-quality";

        var responses = await Task.WhenAll(
            ApiClient.SendAsync(client, HttpMethod.Put, path, token, new { rating = "solid" }),
            ApiClient.SendAsync(client, HttpMethod.Put, path, token, new { rating = "strong" }));
        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var userId = await UserIdAsync(email);
        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.InterviewDrillProgress.SingleAsync(Ct);
            Assert.Equal("ai-engineer", row.ProfileKey);
            Assert.Equal("ai-rag-retrieval-quality", row.DrillId);
            Assert.Contains(row.Rating, new[] { "solid", "strong" });
            return true;
        });
    }

    [Fact]
    public async Task Auth_antiforgery_and_onboarding_gate_apply_to_progress_routes()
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
                anonymous, HttpMethod.Put, $"{BasePath}/ai-engineer/ai-rag-retrieval-quality", null, new { rating = "solid" })).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await ApiClient.SendAsync(anonymous, HttpMethod.Delete, $"{BasePath}/ai-engineer", null, null)).StatusCode);

        var (client, token) = await ApiClient.SignedInAsync(host, email: UniqueEmail("drills-auth"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(BasePath, Ct)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await PutRawAsync(
                client,
                $"{BasePath}/ai-engineer/ai-rag-retrieval-quality",
                null,
                new StringContent("{\"rating\":\"solid\"}", Encoding.UTF8, "application/json"))).StatusCode);
        using var deleteRequest = new HttpRequestMessage(HttpMethod.Delete, $"{BasePath}/ai-engineer");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(deleteRequest, Ct)).StatusCode);
        var saved = await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            $"{BasePath}/ai-engineer/ai-rag-retrieval-quality",
            token,
            new { rating = "solid" });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var rows = await ApiClient.ReadJson(await client.GetAsync(BasePath, Ct));
        Assert.Equal(1, rows.GetArrayLength());
        Assert.Equal("solid", rows[0].GetProperty("rating").GetString());

        var (onboardingClient, _) = await ApiClient.SignedInAsync(
            host, email: UniqueEmail("drills-onboarding"), completeOnboarding: false);
        var blocked = await onboardingClient.GetAsync(BasePath, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal("ONBOARDING_REQUIRED", (await ApiClient.ReadJson(blocked)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Delete_profile_is_idempotent_and_leaves_other_profiles()
    {
        using var host = factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host, email: UniqueEmail("drills-delete"));
        Assert.Equal(
            HttpStatusCode.OK,
            (await ApiClient.SendAsync(
                client, HttpMethod.Put, $"{BasePath}/ai-engineer/ai-rag-retrieval-quality", token, new { rating = "solid" })).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await ApiClient.SendAsync(
                client, HttpMethod.Put, $"{BasePath}/engineering-manager/em-delivery-risk", token, new { rating = "strong" })).StatusCode);

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await ApiClient.SendAsync(client, HttpMethod.Delete, $"{BasePath}/ai-engineer", token, null)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NoContent,
            (await ApiClient.SendAsync(client, HttpMethod.Delete, $"{BasePath}/ai-engineer", token, null)).StatusCode);
        await AssertProblemAsync(
            await ApiClient.SendAsync(client, HttpMethod.Delete, $"{BasePath}/unknown-profile", token, null),
            HttpStatusCode.NotFound,
            "CAREER_PROFILE_NOT_FOUND",
            "Career Profile not found.");

        var rows = (await ApiClient.ReadJson(await client.GetAsync(BasePath, Ct))).EnumerateArray().ToList();
        var row = Assert.Single(rows);
        Assert.Equal("engineering-manager", row.GetProperty("profileKey").GetString());
        Assert.Equal("em-delivery-risk", row.GetProperty("drillId").GetString());
    }

    [Fact]
    public async Task Users_are_isolated_for_list_upsert_and_profile_delete()
    {
        using var host = factory.WithConfig();
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: UniqueEmail("drills-iso-a"));
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: UniqueEmail("drills-iso-b"));
        var path = $"{BasePath}/ai-engineer/ai-rag-retrieval-quality";

        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(clientA, HttpMethod.Put, path, tokenA, new { rating = "solid" })).StatusCode);
        Assert.Equal(0, (await ApiClient.ReadJson(await clientB.GetAsync(BasePath, Ct))).GetArrayLength());
        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(clientB, HttpMethod.Put, path, tokenB, new { rating = "strong" })).StatusCode);

        var listA = await ApiClient.ReadJson(await clientA.GetAsync(BasePath, Ct));
        var listB = await ApiClient.ReadJson(await clientB.GetAsync(BasePath, Ct));
        Assert.Equal("solid", listA[0].GetProperty("rating").GetString());
        Assert.Equal("strong", listB[0].GetProperty("rating").GetString());

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await ApiClient.SendAsync(clientB, HttpMethod.Delete, $"{BasePath}/ai-engineer", tokenB, null)).StatusCode);
        Assert.Equal(0, (await ApiClient.ReadJson(await clientB.GetAsync(BasePath, Ct))).GetArrayLength());
        var remainingA = await ApiClient.ReadJson(await clientA.GetAsync(BasePath, Ct));
        Assert.Equal(1, remainingA.GetArrayLength());
        Assert.Equal("solid", remainingA[0].GetProperty("rating").GetString());
    }

    [Fact]
    public async Task Rating_writes_no_mastery_plan_or_ledger_rows()
    {
        using var host = factory.WithConfig();
        var email = UniqueEmail("drills-nomastery");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);

        var before = await WithUserDbAsync(userId, async db => (
            Skills: await db.SkillAssessments.CountAsync(Ct),
            Plans: await db.LearningPlanItems.CountAsync(Ct),
            Ledger: await db.AiUsageLedger.CountAsync(Ct)));

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            $"{BasePath}/ai-engineer/ai-rag-retrieval-quality",
            token,
            new { rating = "solid" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var after = await WithUserDbAsync(userId, async db => (
            Skills: await db.SkillAssessments.CountAsync(Ct),
            Plans: await db.LearningPlanItems.CountAsync(Ct),
            Ledger: await db.AiUsageLedger.CountAsync(Ct)));
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task Export_includes_own_drill_progress_and_delete_all_clears_only_that_user()
    {
        using var host = factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage());
        var emailA = UniqueEmail("drills-export-a");
        var emailB = UniqueEmail("drills-export-b");
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: emailB);

        Assert.Equal(
            HttpStatusCode.OK,
            (await ApiClient.SendAsync(
                clientA, HttpMethod.Put, $"{BasePath}/ai-engineer/ai-rag-retrieval-quality", tokenA, new { rating = "solid" })).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await ApiClient.SendAsync(
                clientB, HttpMethod.Put, $"{BasePath}/engineering-manager/em-delivery-risk", tokenB, new { rating = "strong" })).StatusCode);

        var exportA = await clientA.GetAsync("/api/v1/account/export", Ct);
        Assert.Equal(HttpStatusCode.OK, exportA.StatusCode);
        var exportAText = await exportA.Content.ReadAsStringAsync(Ct);
        Assert.Contains("\"interviewDrillProgress\"", exportAText, StringComparison.Ordinal);
        var quizIndex = exportAText.IndexOf("\"studyQuizAttempts\"", StringComparison.Ordinal);
        var progressIndex = exportAText.IndexOf("\"interviewDrillProgress\"", StringComparison.Ordinal);
        var ledgerIndex = exportAText.IndexOf("\"usageLedger\"", StringComparison.Ordinal);
        Assert.True(quizIndex >= 0 && quizIndex < progressIndex && progressIndex < ledgerIndex);
        var exportAJson = JsonDocument.Parse(exportAText).RootElement;
        var rowsA = exportAJson.GetProperty("interviewDrillProgress");
        Assert.Equal(1, rowsA.GetArrayLength());
        Assert.Equal("ai-rag-retrieval-quality", rowsA[0].GetProperty("drillId").GetString());
        Assert.Equal("solid", rowsA[0].GetProperty("rating").GetString());
        Assert.DoesNotContain("em-delivery-risk", exportAText, StringComparison.Ordinal);

        var exportBText = await (await clientB.GetAsync("/api/v1/account/export", Ct)).Content.ReadAsStringAsync(Ct);
        Assert.Contains("em-delivery-risk", exportBText, StringComparison.Ordinal);
        Assert.DoesNotContain("ai-rag-retrieval-quality", exportBText, StringComparison.Ordinal);

        var userAId = await UserIdAsync(emailA);
        var userBId = await UserIdAsync(emailB);

        var deleted = await ApiClient.SendAsync(clientA, HttpMethod.Delete, "/api/v1/data", tokenA, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        Assert.Equal(0, await WithUserDbAsync(userAId, db => db.InterviewDrillProgress.CountAsync(Ct)));
        Assert.Equal(1, await WithUserDbAsync(userBId, db => db.InterviewDrillProgress.CountAsync(Ct)));
    }

    [Fact]
    public async Task Account_deletion_cascades_drill_progress()
    {
        using var host = factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage());
        var email = UniqueEmail("drills-account");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        Assert.Equal(
            HttpStatusCode.OK,
            (await ApiClient.SendAsync(
                client, HttpMethod.Put, $"{BasePath}/ai-engineer/ai-rag-retrieval-quality", token, new { rating = "solid" })).StatusCode);
        var userId = await UserIdAsync(email);
        Assert.Equal(1, await WithUserDbAsync(userId, db => db.InterviewDrillProgress.CountAsync(Ct)));

        var deleted = await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/account", token, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        Assert.Equal(0, await WithUserDbAsync(userId, db => db.InterviewDrillProgress.CountAsync(Ct)));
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

internal sealed class MutableTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}
