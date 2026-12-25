using System.Net;
using System.Text.Json;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Glossary;

[Collection("api-progress")]
public sealed class GlossaryEndpointTests(ApiFactory factory)
{
    private const string Path = "/api/v1/glossary";
    private static readonly string[] EntryKeys =
    [
        "aliases",
        "definition",
        "example",
        "id",
        "relatedCompetencies",
        "relatedQuestions",
        "relatedTermIds",
        "term",
    ];
    private static readonly string[] CompetencyKeys =
    [
        "competencyDisplayName",
        "competencyKey",
        "deepLink",
        "profileDisplayName",
        "profileKey",
    ];
    private static readonly string[] QuestionKeys =
    [
        "competencyDisplayName",
        "competencyKey",
        "deepLink",
        "id",
        "level",
        "profileDisplayName",
        "profileKey",
        "question",
    ];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Endpoint_requires_auth_and_completed_onboarding()
    {
        using var host = factory.WithConfig();
        using (var anonymous = host.CreateClient())
        {
            var denied = await anonymous.GetAsync(Path, Ct);
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        }

        var (client, _) = await ApiClient.SignedInAsync(
            host,
            email: UniqueEmail("glossary-onboarding"),
            completeOnboarding: false);
        var blocked = await client.GetAsync(Path, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        var problem = await ApiClient.ReadJson(blocked);
        Assert.Equal("ONBOARDING_REQUIRED", problem.GetProperty("code").GetString());
        Assert.Equal("profile", problem.GetProperty("currentStep").GetString());
    }

    [Fact]
    public async Task Limited_mode_and_outdated_or_withdrawn_consent_users_can_read_glossary()
    {
        using var host = factory.WithConfig();
        var (limitedClient, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("glossary-limited"));
        var limited = await limitedClient.GetAsync(Path, Ct);
        Assert.Equal(HttpStatusCode.OK, limited.StatusCode);

        var email = UniqueEmail("glossary-consent");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        DateTimeOffset? originalAt;
        string? originalVersion;
        DateTimeOffset? originalWithdrawn;
        using (ApiFactory.UserScope(userId))
        await using (var db = factory.CreateDbContextForUser(userId))
        {
            var settings = await db.AppSettings.SingleAsync(Ct);
            originalAt = settings.AiConsentAt;
            originalVersion = settings.AiConsentVersion;
            originalWithdrawn = settings.AiConsentWithdrawnAt;
            settings.AiConsentAt = DateTimeOffset.UtcNow;
            settings.AiConsentVersion = "2026-12-19-user-keys";
            settings.AiConsentWithdrawnAt = null;
            await db.SaveChangesAsync(Ct);
        }

        try
        {
            var outdated = await client.GetAsync(Path, Ct);
            Assert.Equal(HttpStatusCode.OK, outdated.StatusCode);

            using (ApiFactory.UserScope(userId))
            await using (var db = factory.CreateDbContextForUser(userId))
            {
                var settings = await db.AppSettings.SingleAsync(Ct);
                settings.AiConsentAt = DateTimeOffset.UtcNow;
                settings.AiConsentVersion = "2026-12-24-leaderboards";
                settings.AiConsentWithdrawnAt = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(Ct);
            }

            var withdrawn = await client.GetAsync(Path, Ct);
            Assert.Equal(HttpStatusCode.OK, withdrawn.StatusCode);
        }
        finally
        {
            using (ApiFactory.UserScope(userId))
            await using (var db = factory.CreateDbContextForUser(userId))
            {
                var settings = await db.AppSettings.SingleAsync(Ct);
                settings.AiConsentAt = originalAt;
                settings.AiConsentVersion = originalVersion;
                settings.AiConsentWithdrawnAt = originalWithdrawn;
                await db.SaveChangesAsync(Ct);
            }
        }
    }

    [Fact]
    public async Task Success_returns_no_store_ordered_array_exact_shape_and_stored_order()
    {
        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("glossary-shape"));
        var response = await client.GetAsync(Path, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        var body = await ApiClient.ReadJson(response);
        Assert.Equal(JsonValueKind.Array, body.ValueKind);
        var entries = body.EnumerateArray().ToList();
        Assert.Equal(548, entries.Count);

        var order = entries
            .Select(entry => (Term: entry.GetProperty("term").GetString()!, Id: entry.GetProperty("id").GetString()!))
            .ToList();
        var expectedOrder = order
            .OrderBy(item => item.Term, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Id, StringComparer.Ordinal)
            .ToList();
        Assert.Equal(expectedOrder, order);

        foreach (var entry in entries)
        {
            AssertKeys(entry, EntryKeys);
            Assert.Equal(JsonValueKind.Array, entry.GetProperty("aliases").ValueKind);
            Assert.Equal(JsonValueKind.Array, entry.GetProperty("relatedTermIds").ValueKind);
            Assert.Equal(JsonValueKind.Array, entry.GetProperty("relatedCompetencies").ValueKind);
            Assert.Equal(JsonValueKind.Array, entry.GetProperty("relatedQuestions").ValueKind);
            var example = entry.GetProperty("example");
            Assert.True(example.ValueKind is JsonValueKind.String or JsonValueKind.Null);
            foreach (var related in entry.GetProperty("relatedCompetencies").EnumerateArray())
            {
                AssertKeys(related, CompetencyKeys);
                Assert.False(string.IsNullOrWhiteSpace(related.GetProperty("profileKey").GetString()));
                Assert.False(string.IsNullOrWhiteSpace(related.GetProperty("profileDisplayName").GetString()));
                Assert.False(string.IsNullOrWhiteSpace(related.GetProperty("competencyKey").GetString()));
                Assert.False(string.IsNullOrWhiteSpace(related.GetProperty("competencyDisplayName").GetString()));
                Assert.False(string.IsNullOrWhiteSpace(related.GetProperty("deepLink").GetString()));
            }

            foreach (var question in entry.GetProperty("relatedQuestions").EnumerateArray())
            {
                AssertKeys(question, QuestionKeys);
                Assert.Contains(question.GetProperty("level").GetString(), new[] { "junior", "mid", "senior", "architect" });
                Assert.Contains(question.GetProperty("profileKey").GetString()!, new[]
                {
                    "ai-engineer",
                    "cloud-solutions-architect",
                    "data-engineer",
                    "dotnet-backend-engineer",
                    "engineering-manager",
                    "ml-platform-engineer",
                    "platform-sre-engineer",
                    "security-engineer",
                    "forward-deployed-ai-engineer",
                    "data-scientist",
                    "full-stack-product-engineer",
                });
                Assert.False(string.IsNullOrWhiteSpace(question.GetProperty("question").GetString()));
                Assert.False(string.IsNullOrWhiteSpace(question.GetProperty("deepLink").GetString()));
            }
        }

        var fixture = entries.Single(entry => entry.GetProperty("id").GetString() == "ai-retrieval-search");
        Assert.Equal(
            ["hybrid search", "ANN index"],
            fixture.GetProperty("aliases").EnumerateArray().Select(item => item.GetString()).ToArray());
        Assert.Equal(
            ["ai-rag-ingestion-chunking", "ai-llm-mechanics", "embedding", "retrieval-augmented-generation", "context-window"],
            fixture.GetProperty("relatedTermIds").EnumerateArray().Select(item => item.GetString()).ToArray());
        Assert.Equal(
            ["ai-engineer:ai.rag-ingestion-chunking", "ai-engineer:ai.llm-mechanics", "ai-engineer:ai.retrieval-search"],
            fixture.GetProperty("relatedCompetencies").EnumerateArray()
                .Select(item => $"{item.GetProperty("profileKey").GetString()}:{item.GetProperty("competencyKey").GetString()}")
                .ToArray());
        var competencies = fixture.GetProperty("relatedCompetencies").EnumerateArray().ToList();
        Assert.Equal("AI Engineer", competencies[0].GetProperty("profileDisplayName").GetString());
        Assert.Equal("RAG ingestion, chunking and embeddings", competencies[0].GetProperty("competencyDisplayName").GetString());
        Assert.Equal(
            "/career-profiles/ai-engineer/competencies/ai.rag-ingestion-chunking",
            competencies[0].GetProperty("deepLink").GetString());
        Assert.Equal(
            ["ai-engineer:ai.rag-ingestion-chunking:mid:1", "ai-engineer:ai.llm-mechanics:junior:1"],
            fixture.GetProperty("relatedQuestions").EnumerateArray().Select(item => item.GetProperty("id").GetString()).ToArray());
        var questions = fixture.GetProperty("relatedQuestions").EnumerateArray().ToList();
        Assert.Equal("mid", questions[0].GetProperty("level").GetString());
        Assert.Equal("AI Engineer", questions[0].GetProperty("profileDisplayName").GetString());
        Assert.Equal("RAG ingestion, chunking and embeddings", questions[0].GetProperty("competencyDisplayName").GetString());
        Assert.Equal(
            "/drills?profile=ai-engineer&competency=ai.rag-ingestion-chunking&question=ai-engineer%3Aai.rag-ingestion-chunking%3Amid%3A1#prep-bank",
            questions[0].GetProperty("deepLink").GetString());

        var prepResponse = await client.GetAsync("/api/v1/interview-prep/ai-engineer", Ct);
        Assert.Equal(HttpStatusCode.OK, prepResponse.StatusCode);
        var prepItem = (await ApiClient.ReadJson(prepResponse)).GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetString() == "ai-engineer:ai.rag-ingestion-chunking:mid:1");
        Assert.Equal(prepItem.GetProperty("question").GetString(), questions[0].GetProperty("question").GetString());
        Assert.Equal(prepItem.GetProperty("level").GetString(), questions[0].GetProperty("level").GetString());

        var secondAliasFixture = entries.Single(entry => entry.GetProperty("id").GetString() == "security-zero-trust");
        Assert.Equal(
            ["ZTNA", "zero trust"],
            secondAliasFixture.GetProperty("aliases").EnumerateArray().Select(item => item.GetString()).ToArray());

        var raw = await response.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain("\"modelAnswer\"", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("\"rubricSignal\"", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("\"source\"", raw, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Query_strings_are_ignored_and_users_receive_identical_static_response()
    {
        using var host = factory.WithConfig();
        var (clientA, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("glossary-static-a"));
        var (clientB, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("glossary-static-b"));

        var plain = await clientA.GetAsync(Path, Ct);
        var withQuery = await clientA.GetAsync($"{Path}?q=x&profile=y&competency=z&limit=20&unknown=1", Ct);
        var otherUser = await clientB.GetAsync(Path, Ct);

        Assert.Equal(HttpStatusCode.OK, plain.StatusCode);
        Assert.Equal(HttpStatusCode.OK, withQuery.StatusCode);
        Assert.Equal(HttpStatusCode.OK, otherUser.StatusCode);
        var plainText = await plain.Content.ReadAsStringAsync(Ct);
        Assert.Equal(plainText, await withQuery.Content.ReadAsStringAsync(Ct));
        Assert.Equal(plainText, await otherUser.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Glossary_request_writes_nothing_and_makes_no_ai_call()
    {
        using var host = factory.WithConfig();
        var email = UniqueEmail("glossary-readonly");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var before = await SnapshotAsync(client, userId);

        var response = await client.GetAsync(Path, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var after = await SnapshotAsync(client, userId);
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task Unresolved_related_links_are_omitted_defensively()
    {
        using var host = factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("glossary-version-toggle"));
        var baseline = await client.GetAsync(Path, Ct);
        Assert.Equal(HttpStatusCode.OK, baseline.StatusCode);
        var baselineEntries = (await ApiClient.ReadJson(baseline)).EnumerateArray().ToList();
        var baselineFixture = baselineEntries.Single(entry => entry.GetProperty("id").GetString() == "ai-retrieval-search");
        Assert.True(baselineFixture.GetProperty("relatedCompetencies").GetArrayLength() > 0);
        Assert.True(baselineFixture.GetProperty("relatedQuestions").GetArrayLength() > 0);

        await using (var db = factory.CreateDbContext())
        {
            var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == "ai-engineer", Ct);
            var version = await db.CareerProfileVersions.SingleAsync(
                row => row.CareerProfileId == profile.Id && row.VersionNumber == profile.CurrentVersionNumber,
                Ct);
            var originalStatus = version.Status;
            try
            {
                version.Status = "retired";
                await db.SaveChangesAsync(Ct);

                var omitted = await client.GetAsync(Path, Ct);
                Assert.Equal(HttpStatusCode.OK, omitted.StatusCode);
                var omittedBody = await ApiClient.ReadJson(omitted);
                var omittedFixture = omittedBody.EnumerateArray()
                    .Single(entry => entry.GetProperty("id").GetString() == "ai-retrieval-search");
                Assert.Equal(0, omittedFixture.GetProperty("relatedCompetencies").GetArrayLength());
                Assert.Equal(0, omittedFixture.GetProperty("relatedQuestions").GetArrayLength());
                var dotnet = omittedBody.EnumerateArray()
                    .Single(entry => entry.GetProperty("id").GetString() == "dotnet-csharp-type-system");
                Assert.True(dotnet.GetProperty("relatedCompetencies").GetArrayLength() > 0);
            }
            finally
            {
                version.Status = originalStatus;
                await db.SaveChangesAsync(Ct);
            }
        }

        var restored = await client.GetAsync(Path, Ct);
        Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        var restoredFixture = (await ApiClient.ReadJson(restored)).EnumerateArray()
            .Single(entry => entry.GetProperty("id").GetString() == "ai-retrieval-search");
        Assert.True(restoredFixture.GetProperty("relatedCompetencies").GetArrayLength() > 0);
        Assert.True(restoredFixture.GetProperty("relatedQuestions").GetArrayLength() > 0);
    }

    private async Task<TableSnapshot> SnapshotAsync(HttpClient client, Guid userId)
    {
        await using var db = factory.CreateDbContext();
        var response = await client.GetAsync(Path, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string? consentVersion;
        DateTimeOffset? consentAt;
        DateTimeOffset? consentWithdrawn;
        using (ApiFactory.UserScope(userId))
        await using (var userDb = factory.CreateDbContextForUser(userId))
        {
            var settings = await userDb.AppSettings.AsNoTracking().SingleAsync(Ct);
            consentVersion = settings.AiConsentVersion;
            consentAt = settings.AiConsentAt;
            consentWithdrawn = settings.AiConsentWithdrawnAt;
        }

        return new TableSnapshot(
            await db.AiUsageLedger.CountAsync(Ct),
            await db.AuditEvents.CountAsync(Ct),
            await db.PrepBankProgress.CountAsync(Ct),
            await db.InterviewDrillProgress.CountAsync(Ct),
            await db.StudyWorkspaces.CountAsync(Ct),
            await db.UserGeminiApiKeys.CountAsync(Ct),
            consentAt,
            consentVersion,
            consentWithdrawn);
    }

    private async Task<Guid> UserIdAsync(string email)
    {
        await using var db = factory.CreateDbContext();
        return await db.Users
            .Where(row => row.Email == email)
            .Select(row => row.Id)
            .SingleAsync(Ct);
    }

    private static void AssertKeys(JsonElement element, string[] expected)
    {
        var actual = element.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(expected, actual);
    }

    private static string UniqueEmail(string prefix) => $"{prefix}-{Guid.NewGuid():N}@example.test";

    private sealed record TableSnapshot(
        int Ledger,
        int Audit,
        int PrepProgress,
        int DrillProgress,
        int StudyWorkspaces,
        int GeminiKeys,
        DateTimeOffset? ConsentAt,
        string? ConsentVersion,
        DateTimeOffset? ConsentWithdrawn);
}
