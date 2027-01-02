using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Domain.Coding;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.Progress;
using InterviewCoach.Domain.Study;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Drills;
using InterviewCoach.IntegrationTests.Infrastructure;
using InterviewCoach.IntegrationTests.Interviews;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.CareerProfiles;

[Collection("api")]
public sealed class CompetencyHubTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private const string Dotnet = "dotnet-backend-engineer";
    private const string EfCore = "dotnet.efcore-data-access";
    private const string Ai = "ai-engineer";

    private static readonly DateTimeOffset Base = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Endpoint_requires_auth_onboarding_and_active_current_profile()
    {
        using var host = Factory.WithConfig();
        using (var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        }))
        {
            var denied = await anonymous.GetAsync(HubPath(Dotnet, EfCore), Ct);
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        }

        var (onboardingClient, _) = await ApiClient.SignedInAsync(
            host,
            email: UniqueEmail("hub-onboarding"),
            completeOnboarding: false);
        using (onboardingClient)
        {
            var blocked = await onboardingClient.GetAsync(HubPath(Dotnet, EfCore), Ct);
            Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
            var problem = await ApiClient.ReadJson(blocked);
            Assert.Equal("ONBOARDING_REQUIRED", problem.GetProperty("code").GetString());
        }

        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("hub-profile-404"));
        using (client)
        {
            var unknown = await client.GetAsync(HubPath("no-such-profile", EfCore), Ct);
            await AssertProblemAsync(unknown, HttpStatusCode.NotFound, "CAREER_PROFILE_NOT_FOUND", "Career Profile not found.");

            await UpdateProfileAsync(Ai, profile => profile.LifecycleStatus = "retired");
            try
            {
                var retired = await client.GetAsync(HubPath(Ai, "ai.retrieval-search"), Ct);
                await AssertProblemAsync(retired, HttpStatusCode.NotFound, "CAREER_PROFILE_NOT_FOUND", "Career Profile not found.");
            }
            finally
            {
                await UpdateProfileAsync(Ai, profile => profile.LifecycleStatus = "active");
            }

            await UpdateProfileAsync(Ai, profile => profile.CurrentVersionNumber = null);
            try
            {
                var unpublished = await client.GetAsync(HubPath(Ai, "ai.retrieval-search"), Ct);
                await AssertProblemAsync(unpublished, HttpStatusCode.NotFound, "CAREER_PROFILE_NOT_FOUND", "Career Profile not found.");
            }
            finally
            {
                await UpdateProfileAsync(Ai, profile => profile.CurrentVersionNumber = 2);
            }
        }
    }

    [Fact]
    public async Task Unknown_whitespace_case_mismatched_foreign_or_removed_competency_is_404()
    {
        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("hub-comp-404"));
        using (client)
        {
            foreach (var competencyKey in new[]
            {
                "dotnet.no-such-competency",
                "%20",
                "DOTNET.EFCORE-DATA-ACCESS",
                "ai.retrieval-search",
                "dotnet.removed-key",
            })
            {
                var response = await client.GetAsync(HubPath(Dotnet, competencyKey), Ct);
                await AssertProblemAsync(response, HttpStatusCode.NotFound, "COMPETENCY_NOT_FOUND", "Competency not found.");
            }
        }
    }

    [Fact]
    public async Task Returns_public_competency_catalog_resources_prep_previews_drills_and_coding_challenges()
    {
        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("hub-content"));
        using (client)
        {
            var response = await client.GetAsync(HubPath(Dotnet, EfCore), Ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var raw = await response.Content.ReadAsStringAsync(Ct);
            Assert.DoesNotContain("harness", raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("referenceSolution", raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("starterCode", raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("entryPoint", raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("modelAnswer", raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("rubricSignal", raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("evidenceRequirement", raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("scenarioSeeds", raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("anchors", raw, StringComparison.OrdinalIgnoreCase);

            using var document = JsonDocument.Parse(raw);
            var hub = document.RootElement;
            Assert.Equal(
                [
                    "profileKey",
                    "profileDisplayName",
                    "profileVersionNumber",
                    "rubricVersion",
                    "competency",
                    "mastery",
                    "studyResources",
                    "studyWorkspaces",
                    "prepQuestions",
                    "drills",
                    "codingChallenges",
                ],
                hub.EnumerateObject().Select(property => property.Name).ToArray());
            Assert.Equal(Dotnet, hub.GetProperty("profileKey").GetString());
            Assert.Equal(".NET Backend Engineer", hub.GetProperty("profileDisplayName").GetString());
            Assert.Equal(3, hub.GetProperty("profileVersionNumber").GetInt32());
            Assert.Equal("2", hub.GetProperty("rubricVersion").GetString());

            var competency = hub.GetProperty("competency");
            Assert.Equal(
                ["key", "category", "displayName", "description", "coverageWeight", "levelExpectations", "skills"],
                competency.EnumerateObject().Select(property => property.Name).ToArray());
            Assert.Equal(EfCore, competency.GetProperty("key").GetString());
            Assert.Equal("SQL, data modeling, and EF Core", competency.GetProperty("category").GetString());
            Assert.Equal("EF Core data access", competency.GetProperty("displayName").GetString());
            Assert.Equal(
                "Model configuration, query translation, loading strategies, change tracking, concurrency and migrations with EF Core.",
                competency.GetProperty("description").GetString());
            Assert.Equal(0.05m, competency.GetProperty("coverageWeight").GetDecimal());
            var expectations = competency.GetProperty("levelExpectations");
            Assert.Equal(4, expectations.EnumerateObject().Count());
            Assert.Equal(
                "Configures entities, writes LINQ queries that EF Core translates, and runs migrations.",
                expectations.GetProperty("junior").GetString());
            Assert.Equal(
                "Avoids N+1 queries, chooses tracking versus no-tracking and projections, and handles optimistic concurrency.",
                expectations.GetProperty("mid").GetString());
            Assert.Contains("Diagnoses EF Core performance", expectations.GetProperty("senior").GetString());
            Assert.Contains("Decides where an ORM fits", expectations.GetProperty("architect").GetString());
            var skills = competency.GetProperty("skills").EnumerateArray().ToList();
            Assert.Equal(
                ["efcore-modeling", "efcore-query-translation", "efcore-change-tracking", "schema-migrations"],
                skills.Select(skill => skill.GetProperty("key").GetString()).ToArray());
            Assert.All(skills, skill =>
            {
                Assert.Equal(["key", "displayName", "category"], skill.EnumerateObject().Select(property => property.Name).ToArray());
                Assert.Equal("Data", skill.GetProperty("category").GetString());
            });

            var mastery = hub.GetProperty("mastery");
            Assert.Equal(
                [
                    "mastery",
                    "masteryScore",
                    "evidenceCount",
                    "interviewEvidenceCount",
                    "drillEvidenceCount",
                    "codingEvidenceCount",
                    "lastPracticedAt",
                    "nextReviewAt",
                    "reviewDue",
                ],
                mastery.EnumerateObject().Select(property => property.Name).ToArray());
            Assert.Equal("not_started", mastery.GetProperty("mastery").GetString());
            Assert.Equal(JsonValueKind.Null, mastery.GetProperty("masteryScore").ValueKind);
            Assert.Equal(0, mastery.GetProperty("evidenceCount").GetInt32());
            Assert.Equal(0, mastery.GetProperty("interviewEvidenceCount").GetInt32());
            Assert.Equal(0, mastery.GetProperty("drillEvidenceCount").GetInt32());
            Assert.Equal(0, mastery.GetProperty("codingEvidenceCount").GetInt32());
            Assert.Equal(JsonValueKind.Null, mastery.GetProperty("lastPracticedAt").ValueKind);
            Assert.Equal(JsonValueKind.Null, mastery.GetProperty("nextReviewAt").ValueKind);
            Assert.False(mastery.GetProperty("reviewDue").GetBoolean());

            var resources = hub.GetProperty("studyResources").EnumerateArray().ToList();
            Assert.True(resources.Count >= 2);
            Assert.All(resources, resource =>
            {
                Assert.Equal(["kind", "title", "url", "notes"], resource.EnumerateObject().Select(property => property.Name).ToArray());
                Assert.Contains(resource.GetProperty("kind").GetString(), new[] { "knowledge", "community" });
                Assert.False(string.IsNullOrWhiteSpace(resource.GetProperty("title").GetString()));
                Assert.False(string.IsNullOrWhiteSpace(resource.GetProperty("notes").GetString()));
                var url = resource.GetProperty("url").GetString();
                Assert.True(Uri.TryCreate(url, UriKind.Absolute, out var parsed) && parsed.Scheme is "http" or "https");
            });
            Assert.Equal("Efficient Querying - EF Core", resources[0].GetProperty("title").GetString());

            Assert.Empty(hub.GetProperty("studyWorkspaces").EnumerateArray());

            var prepQuestions = hub.GetProperty("prepQuestions").EnumerateArray().ToList();
            Assert.Equal(
                [
                    "dotnet-backend-engineer:dotnet.efcore-data-access:junior:1",
                    "dotnet-backend-engineer:dotnet.efcore-data-access:mid:1",
                    "dotnet-backend-engineer:dotnet.efcore-data-access:senior:1",
                    "dotnet-backend-engineer:dotnet.efcore-data-access:architect:1",
                ],
                prepQuestions.Select(item => item.GetProperty("id").GetString()).ToArray());
            Assert.Equal(["junior", "mid", "senior", "architect"], prepQuestions.Select(item => item.GetProperty("level").GetString()).ToArray());
            Assert.All(prepQuestions, item =>
            {
                Assert.Equal(["id", "level", "question"], item.EnumerateObject().Select(property => property.Name).ToArray());
                Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("question").GetString()));
            });

            var drills = hub.GetProperty("drills").EnumerateArray().ToList();
            Assert.All(drills, drill =>
                Assert.Equal(["id", "title"], drill.EnumerateObject().Select(property => property.Name).ToArray()));
            Assert.Equal(
                [
                    ("dotnet-ef-n-plus-one", "Diagnosing an N+1 query"),
                    ("dotnet-update-returns-204-saves-nothing", "An update that returns 204 but saves nothing"),
                ],
                drills.Select(drill => (drill.GetProperty("id").GetString(), drill.GetProperty("title").GetString())).ToArray());

            var challenges = hub.GetProperty("codingChallenges").EnumerateArray().ToList();
            var challenge = Assert.Single(challenges);
            Assert.Equal(["key", "title", "language", "difficulty"], challenge.EnumerateObject().Select(property => property.Name).ToArray());
            Assert.Equal("keyset-page-filter", challenge.GetProperty("key").GetString());
            Assert.Equal("Keyset page filter", challenge.GetProperty("title").GetString());
            Assert.Equal("csharp", challenge.GetProperty("language").GetString());
            Assert.Equal("medium", challenge.GetProperty("difficulty").GetString());
        }
    }

    [Fact]
    public async Task Consistency_idempotency_hub_lists_the_idempotency_key_challenge()
    {
        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("hub-idempotency"));
        using (client)
        {
            var response = await client.GetAsync(HubPath(Dotnet, "dotnet.consistency-idempotency"), Ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var hub = await ApiClient.ReadJson(response);

            var challenge = Assert.Single(hub.GetProperty("codingChallenges").EnumerateArray().ToList());
            Assert.Equal("idempotency-key-replay", challenge.GetProperty("key").GetString());
            Assert.Equal("Idempotency key replay", challenge.GetProperty("title").GetString());
            Assert.Equal("csharp", challenge.GetProperty("language").GetString());
            Assert.Equal("hard", challenge.GetProperty("difficulty").GetString());
        }
    }

    [Fact]
    public async Task Mastery_and_workspaces_match_learning_plan_and_hide_other_users_data()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var emailA = UniqueEmail("hub-mastery-a");
        var emailB = UniqueEmail("hub-mastery-b");
        var (clientA, _) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, _) = await ApiClient.SignedInAsync(host, email: emailB);
        using (clientA)
        using (clientB)
        {
            var userIdA = await UserIdAsync(emailA);
            var userIdB = await UserIdAsync(emailB);
            var planItemId = await SeedPlanItemAsync(userIdA, Dotnet, EfCore);
            await SeedInterviewEvidenceAsync(userIdA, Dotnet, EfCore, 8, Base.AddDays(-5));
            await SeedInterviewEvidenceAsync(userIdA, Dotnet, EfCore, null, Base.AddDays(-4));
            await SeedPracticeDrillAsync(userIdA, Dotnet, EfCore, "Explain EF Core tracking.", 6, Base.AddDays(-3));
            await SeedPracticeDrillAsync(userIdA, Dotnet, EfCore, "Unscored evaluated drill.", null, Base.AddDays(-2));
            await SeedPracticeDrillAsync(
                userIdA, Dotnet, "prep-brief", "Model configuration and migrations with EF Core", 8, Base.AddDays(-1));
            await SeedCodingAttemptAsync(userIdA, Dotnet, "keyset-page-filter", 4, 4, "passed", Base.AddHours(-12));
            await SeedCodingAttemptAsync(userIdA, Dotnet, "distinct-in-order", 4, 4, "passed", Base.AddHours(-12));
            var reviewedAt = Base.AddHours(-2);
            await SeedReviewCompletionAsync(userIdA, planItemId, reviewedAt);

            var newerId = await SeedWorkspaceAsync(userIdA, Dotnet, EfCore, "Newer workspace", Base.AddHours(-3));
            var tieA = await SeedWorkspaceAsync(
                userIdA, Dotnet, EfCore, "Same time A", Base.AddDays(-1), Guid.Parse("00000000-0000-0000-0000-000000000001"));
            var tieB = await SeedWorkspaceAsync(
                userIdA, Dotnet, EfCore, "Same time B", Base.AddDays(-1), Guid.Parse("00000000-0000-0000-0000-000000000002"));
            var olderId = await SeedWorkspaceAsync(userIdA, Dotnet, EfCore, "Older workspace", Base.AddDays(-2));
            await SeedWorkspaceAsync(userIdA, Dotnet, "dotnet.sql-query-performance", "Other competency", Base);
            var otherUserWorkspaceId = await SeedWorkspaceAsync(userIdB, Dotnet, EfCore, "Other user workspace", Base);

            var hubResponse = await clientA.GetAsync(HubPath(Dotnet, EfCore), Ct);
            Assert.Equal(HttpStatusCode.OK, hubResponse.StatusCode);
            var hub = await ApiClient.ReadJson(hubResponse);
            var mastery = hub.GetProperty("mastery");
            Assert.Equal("proficient", mastery.GetProperty("mastery").GetString());
            Assert.Equal(80, mastery.GetProperty("masteryScore").GetInt32());
            Assert.Equal(5, mastery.GetProperty("evidenceCount").GetInt32());
            Assert.Equal(2, mastery.GetProperty("interviewEvidenceCount").GetInt32());
            Assert.Equal(2, mastery.GetProperty("drillEvidenceCount").GetInt32());
            Assert.Equal(1, mastery.GetProperty("codingEvidenceCount").GetInt32());
            Assert.Equal(Base.AddHours(-12), mastery.GetProperty("lastPracticedAt").GetDateTimeOffset());
            Assert.Equal(reviewedAt.AddDays(7), mastery.GetProperty("nextReviewAt").GetDateTimeOffset());
            Assert.False(mastery.GetProperty("reviewDue").GetBoolean());

            var plan = await ApiClient.ReadJson(await clientA.GetAsync(
                $"/api/v1/learning-plan?careerProfileKey={Dotnet}", Ct));
            var planItem = plan.GetProperty("items").EnumerateArray()
                .Single(item => item.GetProperty("competencyKey").GetString() == EfCore);
            Assert.Equal(mastery.GetProperty("mastery").GetString(), planItem.GetProperty("mastery").GetString());
            Assert.Equal(mastery.GetProperty("masteryScore").GetInt32(), planItem.GetProperty("masteryScore").GetInt32());
            Assert.Equal(mastery.GetProperty("evidenceCount").GetInt32(), planItem.GetProperty("evidenceCount").GetInt32());
            Assert.Equal(
                mastery.GetProperty("interviewEvidenceCount").GetInt32(),
                planItem.GetProperty("interviewEvidenceCount").GetInt32());
            Assert.Equal(mastery.GetProperty("drillEvidenceCount").GetInt32(), planItem.GetProperty("drillEvidenceCount").GetInt32());
            Assert.Equal(mastery.GetProperty("codingEvidenceCount").GetInt32(), planItem.GetProperty("codingEvidenceCount").GetInt32());
            Assert.Equal(
                mastery.GetProperty("lastPracticedAt").GetDateTimeOffset(),
                planItem.GetProperty("lastPracticedAt").GetDateTimeOffset());
            Assert.Equal(
                mastery.GetProperty("nextReviewAt").GetDateTimeOffset(),
                planItem.GetProperty("nextReviewAt").GetDateTimeOffset());
            Assert.Equal(mastery.GetProperty("reviewDue").GetBoolean(), planItem.GetProperty("reviewDue").GetBoolean());

            var workspaces = hub.GetProperty("studyWorkspaces").EnumerateArray().ToList();
            Assert.Equal(
                [newerId, tieA, tieB, olderId],
                workspaces.Select(workspace => workspace.GetProperty("id").GetGuid()).ToArray());
            Assert.Equal(
                ["Newer workspace", "Same time A", "Same time B", "Older workspace"],
                workspaces.Select(workspace => workspace.GetProperty("topic").GetString()).ToArray());
            Assert.All(workspaces, workspace =>
                Assert.Equal(["id", "topic", "updatedAt"], workspace.EnumerateObject().Select(property => property.Name).ToArray()));

            var otherUserHub = await ApiClient.ReadJson(await clientB.GetAsync(HubPath(Dotnet, EfCore), Ct));
            Assert.Equal("not_started", otherUserHub.GetProperty("mastery").GetProperty("mastery").GetString());
            var otherUserWorkspaces = otherUserHub.GetProperty("studyWorkspaces").EnumerateArray().ToList();
            var otherUserWorkspace = Assert.Single(otherUserWorkspaces);
            Assert.Equal(otherUserWorkspaceId, otherUserWorkspace.GetProperty("id").GetGuid());
            Assert.Equal("Other user workspace", otherUserWorkspace.GetProperty("topic").GetString());

            await ExecuteUserDbAsync(userIdA, async db =>
            {
                var item = await db.LearningPlanItems.SingleAsync(row => row.Id == planItemId, Ct);
                item.Status = "completed";
                item.CompletedAt = Base.AddHours(-1);
                await db.SaveChangesAsync(Ct);
            });
            var afterCompletion = await ApiClient.ReadJson(await clientA.GetAsync(HubPath(Dotnet, EfCore), Ct));
            var afterMastery = afterCompletion.GetProperty("mastery");
            Assert.Equal("proficient", afterMastery.GetProperty("mastery").GetString());
            Assert.Equal(80, afterMastery.GetProperty("masteryScore").GetInt32());
            Assert.Equal(5, afterMastery.GetProperty("evidenceCount").GetInt32());
            Assert.Equal(Base.AddHours(-12).AddDays(7), afterMastery.GetProperty("nextReviewAt").GetDateTimeOffset());
            Assert.False(afterMastery.GetProperty("reviewDue").GetBoolean());
        }
    }

    [Fact]
    public async Task Review_timing_requires_an_active_learning_plan_item_and_ignores_orphans_and_completed_items()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("hub-review-timing");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        using (client)
        {
            var userId = await UserIdAsync(email);
            var activeItemId = await SeedPlanItemAsync(userId, Dotnet, "dotnet.sql-query-performance");
            await SeedInterviewEvidenceAsync(userId, Dotnet, "dotnet.sql-query-performance", 8, Base.AddDays(-2));
            var reviewedAt = Base.AddHours(-3);
            await SeedReviewCompletionAsync(userId, activeItemId, reviewedAt);

            var withActive = await ApiClient.ReadJson(await client.GetAsync(
                HubPath(Dotnet, "dotnet.sql-query-performance"), Ct));
            var activeMastery = withActive.GetProperty("mastery");
            Assert.Equal("developing", activeMastery.GetProperty("mastery").GetString());
            Assert.Equal(80, activeMastery.GetProperty("masteryScore").GetInt32());
            Assert.Equal(1, activeMastery.GetProperty("evidenceCount").GetInt32());
            Assert.Equal(1, activeMastery.GetProperty("interviewEvidenceCount").GetInt32());
            Assert.Equal(0, activeMastery.GetProperty("drillEvidenceCount").GetInt32());
            Assert.Equal(0, activeMastery.GetProperty("codingEvidenceCount").GetInt32());
            Assert.Equal(Base.AddDays(-2), activeMastery.GetProperty("lastPracticedAt").GetDateTimeOffset());
            Assert.Equal(reviewedAt.AddDays(1), activeMastery.GetProperty("nextReviewAt").GetDateTimeOffset());
            Assert.False(activeMastery.GetProperty("reviewDue").GetBoolean());

            await ExecuteUserDbAsync(userId, async db =>
            {
                var item = await db.LearningPlanItems.SingleAsync(row => row.Id == activeItemId, Ct);
                item.Status = "completed";
                item.CompletedAt = Base.AddHours(-1);
                await db.SaveChangesAsync(Ct);
            });
            var afterCompleted = await ApiClient.ReadJson(await client.GetAsync(
                HubPath(Dotnet, "dotnet.sql-query-performance"), Ct));
            var completedMastery = afterCompleted.GetProperty("mastery");
            Assert.Equal("developing", completedMastery.GetProperty("mastery").GetString());
            Assert.Equal(80, completedMastery.GetProperty("masteryScore").GetInt32());
            Assert.Equal(1, completedMastery.GetProperty("evidenceCount").GetInt32());
            Assert.Equal(Base.AddDays(-1), completedMastery.GetProperty("nextReviewAt").GetDateTimeOffset());
            Assert.True(completedMastery.GetProperty("reviewDue").GetBoolean());

            var completedItemId = await SeedPlanItemAsync(userId, Dotnet, "dotnet.relational-modeling", status: "completed");
            await SeedInterviewEvidenceAsync(userId, Dotnet, "dotnet.relational-modeling", 8, Base.AddDays(-2));
            await SeedReviewCompletionAsync(userId, completedItemId, Base.AddHours(-3));
            await SeedReviewCompletionAsync(userId, Guid.NewGuid(), Base.AddHours(-3));

            var withOrphan = await ApiClient.ReadJson(await client.GetAsync(
                HubPath(Dotnet, "dotnet.relational-modeling"), Ct));
            var orphanMastery = withOrphan.GetProperty("mastery");
            Assert.Equal("developing", orphanMastery.GetProperty("mastery").GetString());
            Assert.Equal(1, orphanMastery.GetProperty("evidenceCount").GetInt32());
            Assert.Equal(Base.AddDays(-1), orphanMastery.GetProperty("nextReviewAt").GetDateTimeOffset());
            Assert.True(orphanMastery.GetProperty("reviewDue").GetBoolean());
        }
    }

    [Fact]
    public async Task Prep_previews_require_current_profile_version_and_tracks_without_challenges_are_empty()
    {
        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("hub-prep-version"));
        using (client)
        {
            var currentResponse = await client.GetAsync(HubPath(Ai, "ai.retrieval-search"), Ct);
            Assert.Equal(HttpStatusCode.OK, currentResponse.StatusCode);
            var current = await ApiClient.ReadJson(currentResponse);
            Assert.Equal(4, current.GetProperty("prepQuestions").GetArrayLength());
            Assert.Equal(
                "ai-engineer:ai.retrieval-search:junior:1",
                current.GetProperty("prepQuestions")[0].GetProperty("id").GetString());
            Assert.Equal(
                ["cosine-similarity", "reciprocal-rank-fusion"],
                current.GetProperty("codingChallenges").EnumerateArray()
                    .Select(item => item.GetProperty("key").GetString()).ToArray());
            Assert.Equal(
                ["ai-rag-retrieval-quality"],
                current.GetProperty("drills").EnumerateArray()
                    .Select(item => item.GetProperty("id").GetString()).ToArray());
            var resourceCount = current.GetProperty("studyResources").GetArrayLength();
            Assert.True(resourceCount > 0);

            var originalVersion = await CurrentVersionAsync(Ai);
            await UpdateProfileAsync(Ai, profile => profile.CurrentVersionNumber = 1);
            try
            {
                var mismatchResponse = await client.GetAsync(HubPath(Ai, "ai.retrieval-search"), Ct);
                Assert.Equal(HttpStatusCode.OK, mismatchResponse.StatusCode);
                var mismatch = await ApiClient.ReadJson(mismatchResponse);
                Assert.Equal(1, mismatch.GetProperty("profileVersionNumber").GetInt32());
                Assert.Empty(mismatch.GetProperty("prepQuestions").EnumerateArray());
                Assert.Equal(resourceCount, mismatch.GetProperty("studyResources").GetArrayLength());
                Assert.Equal(2, mismatch.GetProperty("codingChallenges").GetArrayLength());
                Assert.Equal(1, mismatch.GetProperty("drills").GetArrayLength());
                Assert.Equal("not_started", mismatch.GetProperty("mastery").GetProperty("mastery").GetString());
            }
            finally
            {
                await UpdateProfileAsync(Ai, profile => profile.CurrentVersionNumber = originalVersion);
            }

            var managerResponse = await client.GetAsync(
                HubPath("engineering-manager", "engineering.people-management"), Ct);
            Assert.Equal(HttpStatusCode.OK, managerResponse.StatusCode);
            var manager = await ApiClient.ReadJson(managerResponse);
            Assert.Equal("engineering-manager", manager.GetProperty("profileKey").GetString());
            Assert.Equal(6, manager.GetProperty("profileVersionNumber").GetInt32());
            Assert.Empty(manager.GetProperty("codingChallenges").EnumerateArray());
            Assert.Equal(
                ["em-performance-conversation"],
                manager.GetProperty("drills").EnumerateArray()
                    .Select(item => item.GetProperty("id").GetString()).ToArray());
            // Every profile now has architect questions, which come after senior.
            Assert.Equal(
                ["junior", "mid", "senior", "architect"],
                manager.GetProperty("prepQuestions").EnumerateArray()
                    .Select(item => item.GetProperty("level").GetString()).ToArray());

            // This profile has architect questions, which must come after senior.
            var cloudResponse = await client.GetAsync(
                HubPath("cloud-solutions-architect", "cloud.cost-finops"), Ct);
            Assert.Equal(HttpStatusCode.OK, cloudResponse.StatusCode);
            var cloud = await ApiClient.ReadJson(cloudResponse);
            Assert.Equal(
                ["junior", "mid", "senior", "architect"],
                cloud.GetProperty("prepQuestions").EnumerateArray()
                    .Select(item => item.GetProperty("level").GetString()).ToArray());
            Assert.True(manager.GetProperty("studyResources").GetArrayLength() > 0);
        }
    }

    [Fact]
    public async Task Hub_is_key_free_read_only_and_writes_nothing()
    {
        // The next review falls six days after Base, so the host's clock stays at Base.
        using var host = HostWithClock(new MutableTimeProvider(Base));
        var email = UniqueEmail("hub-readonly");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        using (client)
        {
            var userId = await UserIdAsync(email);
            var planItemId = await SeedPlanItemAsync(userId, Dotnet, EfCore);
            await SeedInterviewEvidenceAsync(userId, Dotnet, EfCore, 8, Base.AddDays(-1));
            await SeedPracticeDrillAsync(userId, Dotnet, EfCore, "Explain EF Core tracking.", 8, Base.AddDays(-1));
            await SeedCodingAttemptAsync(userId, Dotnet, "keyset-page-filter", 4, 4, "passed", Base.AddDays(-1));
            await SeedWorkspaceAsync(userId, Dotnet, EfCore, "Existing workspace", Base.AddDays(-1));
            await SeedReviewCompletionAsync(userId, planItemId, Base.AddDays(-1));

            var consent = await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/settings/consent", token, null);
            Assert.Equal(HttpStatusCode.NoContent, consent.StatusCode);

            var before = await SnapshotCountsAsync(userId);
            var response = await client.GetAsync(HubPath(Dotnet, EfCore), Ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var hub = await ApiClient.ReadJson(response);
            var mastery = hub.GetProperty("mastery");
            Assert.Equal("proficient", mastery.GetProperty("mastery").GetString());
            Assert.Equal(87, mastery.GetProperty("masteryScore").GetInt32());
            Assert.Equal(3, mastery.GetProperty("evidenceCount").GetInt32());
            Assert.Equal(1, mastery.GetProperty("interviewEvidenceCount").GetInt32());
            Assert.Equal(1, mastery.GetProperty("drillEvidenceCount").GetInt32());
            Assert.Equal(1, mastery.GetProperty("codingEvidenceCount").GetInt32());
            Assert.Equal(Base.AddDays(6), mastery.GetProperty("nextReviewAt").GetDateTimeOffset());
            Assert.False(mastery.GetProperty("reviewDue").GetBoolean());

            var after = await SnapshotCountsAsync(userId);
            Assert.Equal(before, after);
        }
    }

    private static string HubPath(string profileKey, string competencyKey) =>
        $"/api/v1/career-profiles/{profileKey}/competencies/{competencyKey}/hub";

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

    private WebApplicationFactory<Program> HostWithClock(TimeProvider clock) =>
        Factory.WithConfig().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton(clock)));

    private static string UniqueEmail(string prefix) => $"{prefix}-{Guid.NewGuid():N}@example.test";

    private async Task<Guid> UserIdAsync(string email)
    {
        await using var db = Factory.CreateDbContext();
        return await db.Users
            .Where(row => row.Email == email)
            .Select(row => row.Id)
            .SingleAsync(Ct);
    }

    private async Task<T> WithUserDbAsync<T>(Guid userId, Func<AppDbContext, Task<T>> action)
    {
        using var scope = ApiFactory.UserScope(userId);
        await using var db = Factory.CreateDbContextForUser(userId);
        return await action(db);
    }

    private async Task ExecuteUserDbAsync(Guid userId, Func<AppDbContext, Task> action) =>
        await WithUserDbAsync(userId, async db =>
        {
            await action(db);
            return true;
        });

    private async Task UpdateProfileAsync(string profileKey, Action<CareerProfile> update)
    {
        await using var db = Factory.CreateDbContext();
        var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == profileKey, Ct);
        update(profile);
        await db.SaveChangesAsync(Ct);
    }

    private async Task<int?> CurrentVersionAsync(string profileKey)
    {
        await using var db = Factory.CreateDbContext();
        return await db.CareerProfiles
            .Where(row => row.ProfileKey == profileKey)
            .Select(row => row.CurrentVersionNumber)
            .SingleAsync(Ct);
    }

    private static async Task<(CareerProfile Profile, CareerProfileVersion Version)> ProfileAsync(
        AppDbContext db,
        string profileKey)
    {
        var profile = await db.CareerProfiles
            .AsNoTracking()
            .SingleAsync(row => row.ProfileKey == profileKey, Ct);
        var version = await db.CareerProfileVersions
            .AsNoTracking()
            .SingleAsync(
                row => row.CareerProfileId == profile.Id
                    && row.VersionNumber == profile.CurrentVersionNumber
                    && row.Status == "published",
                Ct);
        return (profile, version);
    }

    private async Task<Guid> SeedPlanItemAsync(
        Guid userId,
        string profileKey,
        string competencyKey,
        string status = "active")
    {
        var itemId = Guid.NewGuid();
        await ExecuteUserDbAsync(userId, async db =>
        {
            var profileId = await db.CareerProfiles
                .Where(profile => profile.ProfileKey == profileKey)
                .Select(profile => profile.Id)
                .SingleAsync(Ct);
            db.LearningPlanItems.Add(new LearningPlanItem
            {
                Id = itemId,
                CareerProfileId = profileId,
                CompetencyKey = competencyKey,
                Status = status,
                CreatedAt = Base,
                UpdatedAt = Base,
                CompletedAt = status == "completed" ? Base : null,
            });
            await db.SaveChangesAsync(Ct);
        });
        return itemId;
    }

    private async Task SeedReviewCompletionAsync(Guid userId, Guid itemId, DateTimeOffset completedAt)
    {
        await ExecuteUserDbAsync(userId, async db =>
        {
            db.ReviewCompletions.Add(new ReviewCompletion
            {
                Id = Guid.NewGuid(),
                Source = ReviewQueueRules.SourceLearningPlan,
                ItemKey = ReviewQueueRules.LearningPlanKey(itemId),
                CompletedAt = completedAt,
                NextReviewAt = completedAt.AddDays(1),
            });
            await db.SaveChangesAsync(Ct);
        });
    }

    private async Task SeedInterviewEvidenceAsync(
        Guid userId,
        string profileKey,
        string competencyKey,
        int? score,
        DateTimeOffset at)
    {
        await ExecuteUserDbAsync(userId, async db =>
        {
            var (profile, version) = await ProfileAsync(db, profileKey);
            var interviewId = Guid.NewGuid();
            var turnId = Guid.NewGuid();
            db.Interviews.Add(new Interview
            {
                Id = interviewId,
                Status = InterviewStatuses.Ended,
                CareerProfileKey = profile.ProfileKey,
                CareerProfileId = profile.Id,
                CareerProfileVersionId = version.Id,
                ProfileVersionNumber = version.VersionNumber,
                RubricVersion = version.RubricVersion,
                Mode = InterviewModes.Interview,
                Channel = InterviewChannels.Text,
                TargetLevel = InterviewTargetLevels.Mid,
                StartingLevel = InterviewTargetLevels.Mid,
                TargetRoleTitle = "Engineer",
                DurationLimitMinutes = 30,
                Plan = "{}",
                EndedAt = at,
                LastCheckpointAt = at,
                CreatedAt = at,
                UpdatedAt = at,
            });
            db.InterviewTurns.Add(new InterviewTurn
            {
                Id = turnId,
                InterviewId = interviewId,
                Sequence = 1,
                Question = "Question?",
                Answer = "Answer.",
                CompetencyKey = competencyKey,
                QuestionType = "concept",
                CreatedAt = at,
                AnsweredAt = at,
            });
            await db.SaveChangesAsync(Ct);
            db.AnswerEvaluations.Add(new AnswerEvaluation
            {
                Id = Guid.NewGuid(),
                InterviewId = interviewId,
                TurnId = turnId,
                JudgedLevel = "mid",
                RubricVersion = version.RubricVersion,
                Scores = EvaluationJson(score),
                ModelId = "test-reasoning",
                PromptVersion = "answer-eval-5",
                CreatedAt = at,
                UpdatedAt = at,
            });
            await db.SaveChangesAsync(Ct);
        });
    }

    private async Task SeedPracticeDrillAsync(
        Guid userId,
        string profileKey,
        string competencyKey,
        string question,
        int? score,
        DateTimeOffset at)
    {
        await ExecuteUserDbAsync(userId, async db =>
        {
            var (profile, version) = await ProfileAsync(db, profileKey);
            var sourceInterviewId = Guid.NewGuid();
            var sourceTurnId = Guid.NewGuid();
            db.Interviews.Add(new Interview
            {
                Id = sourceInterviewId,
                Status = InterviewStatuses.Ended,
                CareerProfileKey = profile.ProfileKey,
                CareerProfileId = profile.Id,
                CareerProfileVersionId = version.Id,
                ProfileVersionNumber = version.VersionNumber,
                RubricVersion = version.RubricVersion,
                Mode = InterviewModes.Interview,
                Channel = InterviewChannels.Text,
                TargetLevel = InterviewTargetLevels.Mid,
                StartingLevel = InterviewTargetLevels.Mid,
                TargetRoleTitle = "Engineer",
                DurationLimitMinutes = 30,
                Plan = "{}",
                EndedAt = at,
                LastCheckpointAt = at,
                CreatedAt = at,
                UpdatedAt = at,
            });
            db.InterviewTurns.Add(new InterviewTurn
            {
                Id = sourceTurnId,
                InterviewId = sourceInterviewId,
                Sequence = 1,
                Question = question,
                Answer = "Answer.",
                CompetencyKey = competencyKey,
                QuestionType = "technical",
                CreatedAt = at,
                AnsweredAt = at,
            });
            await db.SaveChangesAsync(Ct);
            db.PracticeDrills.Add(new PracticeDrill
            {
                Id = Guid.NewGuid(),
                SourceInterviewId = sourceInterviewId,
                SourceTurnId = sourceTurnId,
                CareerProfileId = profile.Id,
                CareerProfileVersionId = version.Id,
                Question = question,
                CompetencyKey = competencyKey,
                QuestionType = "technical",
                TargetLevel = InterviewTargetLevels.Mid,
                JudgedLevel = InterviewTargetLevels.Mid,
                Status = PracticeDrillStatuses.Evaluated,
                Evaluation = EvaluationJson(score),
                EvaluatedAt = at,
                CreatedAt = at,
                UpdatedAt = at,
            });
            await db.SaveChangesAsync(Ct);
        });
    }

    private async Task SeedCodingAttemptAsync(
        Guid userId,
        string profileKey,
        string challengeKey,
        int passedTests,
        int totalTests,
        string status,
        DateTimeOffset at)
    {
        await ExecuteUserDbAsync(userId, async db =>
        {
            db.CodingAttempts.Add(new CodingAttempt
            {
                Id = Guid.NewGuid(),
                ChallengeKey = challengeKey,
                Language = "csharp",
                CareerProfileKey = profileKey,
                Code = "x = 1",
                Status = status,
                PassedTests = passedTests,
                TotalTests = totalTests,
                Result = "{}",
                CreatedAt = at,
            });
            await db.SaveChangesAsync(Ct);
        });
    }

    private async Task<Guid> SeedWorkspaceAsync(
        Guid userId,
        string profileKey,
        string competencyKey,
        string topic,
        DateTimeOffset updatedAt,
        Guid? id = null)
    {
        var workspaceId = id ?? Guid.NewGuid();
        await ExecuteUserDbAsync(userId, async db =>
        {
            var profileId = await db.CareerProfiles
                .Where(profile => profile.ProfileKey == profileKey)
                .Select(profile => profile.Id)
                .SingleAsync(Ct);
            db.StudyWorkspaces.Add(new StudyWorkspace
            {
                Id = workspaceId,
                Topic = topic,
                CareerProfileId = profileId,
                CompetencyKey = competencyKey,
                CreatedAt = updatedAt,
                UpdatedAt = updatedAt,
            });
            await db.SaveChangesAsync(Ct);
        });
        return workspaceId;
    }

    private static string EvaluationJson(int? score) =>
        score is null
            ? """{"dimensions":[{"key":"technical_accuracy","score":null}]}"""
            : $$"""{"dimensions":[{"key":"technical_accuracy","displayName":"Technical Accuracy","score":{{score}},"assessed":true,"evidence":"Evidence."}],"strengths":[],"weaknesses":[],"improvedAnswer":""}""";

    private sealed record TableCounts(
        int SkillAssessments,
        int LearningPlanItems,
        int InterviewDrillProgress,
        int ReviewCompletions,
        int StudyWorkspaces,
        int StudyLessons,
        int StudyQuizAttempts,
        int PracticeDrills,
        int CodingAttempts,
        int Interviews,
        int AnswerEvaluations,
        int LearningRecommendations,
        int AiUsageLedger,
        int AppSettings);

    private async Task<TableCounts> SnapshotCountsAsync(Guid userId) =>
        await WithUserDbAsync(userId, async db => new TableCounts(
            await db.SkillAssessments.CountAsync(Ct),
            await db.LearningPlanItems.CountAsync(Ct),
            await db.InterviewDrillProgress.CountAsync(Ct),
            await db.ReviewCompletions.CountAsync(Ct),
            await db.StudyWorkspaces.CountAsync(Ct),
            await db.StudyLessons.CountAsync(Ct),
            await db.StudyQuizAttempts.CountAsync(Ct),
            await db.PracticeDrills.CountAsync(Ct),
            await db.CodingAttempts.CountAsync(Ct),
            await db.Interviews.CountAsync(Ct),
            await db.AnswerEvaluations.CountAsync(Ct),
            await db.LearningRecommendations.CountAsync(Ct),
            await db.AiUsageLedger.CountAsync(Ct),
            await db.AppSettings.CountAsync(Ct)));
}
