using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using InterviewCoach.Application.Settings;
using InterviewCoach.Domain.PrepBank;
using InterviewCoach.Domain.Progress;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace InterviewCoach.IntegrationTests.Users;

[Collection("api")]
public sealed class MultiUserFeatureTests(ApiFactory factory)
{
    private const string CurrentConsent = "2026-12-22-grounded-explainer";

    [Fact]
    public async Task Onboarding_gate_limited_mode_and_sticky_completion()
    {
        using var host = factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(
            host,
            email: "onboard1@example.test",
            completeOnboarding: false);

        var blocked = await client.GetAsync("/api/v1/interviews", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        var problem = await ApiClient.ReadJson(blocked);
        Assert.Equal("ONBOARDING_REQUIRED", problem.GetProperty("code").GetString());
        Assert.Equal("profile", problem.GetProperty("currentStep").GetString());

        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            "/api/v1/developer-profile",
            token,
            new { displayName = "New User", currentRole = "Engineer" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            "/api/v1/career-profile-selections",
            token,
            new
            {
                profileKeys = new[] { "dotnet-backend-engineer", "ai-engineer" },
                primaryProfileKey = "ai-engineer",
            })).StatusCode);

        var missingAck = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/onboarding/limited-mode", token, new { });
        Assert.Equal(HttpStatusCode.BadRequest, missingAck.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/onboarding/limited-mode", token, new { acknowledge = true })).StatusCode);
        var afterAck = await ApiClient.ReadJson(await client.GetAsync("/api/v1/onboarding", TestContext.Current.CancellationToken));
        Assert.Equal("consent", afterAck.GetProperty("currentStep").GetString());
        Assert.Equal("ai-engineer", afterAck.GetProperty("steps").GetProperty("careerProfiles").GetProperty("primaryProfileKey").GetString());

        var consent = await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/settings/consent", token, new { version = CurrentConsent });
        Assert.Equal(HttpStatusCode.NoContent, consent.StatusCode);

        var onboarding = await ApiClient.ReadJson(await client.GetAsync("/api/v1/onboarding", TestContext.Current.CancellationToken));
        Assert.NotEqual(JsonValueKind.Null, onboarding.GetProperty("completedAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, onboarding.GetProperty("currentStep").ValueKind);
        var bootstrap = await ApiClient.ReadJson(await client.GetAsync("/api/v1/bootstrap", TestContext.Current.CancellationToken));
        Assert.True(bootstrap.GetProperty("onboarding").GetProperty("complete").GetBoolean());
        Assert.False(bootstrap.GetProperty("aiAccess").GetProperty("aiAvailable").GetBoolean());
        Assert.True(bootstrap.GetProperty("aiAccess").GetProperty("limitedMode").GetBoolean());
        Assert.Equal("missing", bootstrap.GetProperty("aiAccess").GetProperty("keyState").GetString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/interviews", TestContext.Current.CancellationToken)).StatusCode);

        await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/settings/consent", token, null);
        var afterWithdraw = await ApiClient.ReadJson(await client.GetAsync("/api/v1/onboarding", TestContext.Current.CancellationToken));
        Assert.Equal("consent", afterWithdraw.GetProperty("currentStep").GetString());
        Assert.NotEqual(JsonValueKind.Null, afterWithdraw.GetProperty("completedAt").ValueKind);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/interviews", TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Profile_saved_last_sets_completion()
    {
        using var host = factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(
            host,
            email: "onboard2@example.test",
            completeOnboarding: false);
        await ApiClient.SendAsync(client, HttpMethod.Put, "/api/v1/career-profile-selections", token,
            new { profileKeys = new[] { "dotnet-backend-engineer" }, primaryProfileKey = "dotnet-backend-engineer" });
        await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/onboarding/limited-mode", token, new { acknowledge = true });
        await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/settings/consent", token, new { version = CurrentConsent });
        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(client, HttpMethod.Put, "/api/v1/developer-profile", token,
            new { displayName = "Last Step", currentRole = "Engineer" })).StatusCode);
        var onboarding = await ApiClient.ReadJson(await client.GetAsync("/api/v1/onboarding", TestContext.Current.CancellationToken));
        Assert.NotEqual(JsonValueKind.Null, onboarding.GetProperty("completedAt").ValueKind);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/developer-profile", TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Key_lifecycle_is_encrypted_masked_revocable_and_owner_app_key_is_bounded()
    {
        var verifier = new FakeGeminiKeyVerifier();
        using var host = factory.WithGeminiKeyVerifier(verifier);
        var (client, token) = await ApiClient.SignedInAsync(host, email: "key1@example.test");
        const string plaintext = "AIza-test-secret-9876";

        var missing = await ApiClient.ReadJson(await client.GetAsync("/api/v1/settings/gemini-key", TestContext.Current.CancellationToken));
        Assert.Equal("missing", missing.GetProperty("state").GetString());

        var saved = await ApiClient.SendAsync(client, HttpMethod.Put, "/api/v1/settings/gemini-key", token, new { apiKey = plaintext });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var savedBody = await saved.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain(plaintext, savedBody, StringComparison.Ordinal);
        var metadata = JsonDocument.Parse(savedBody).RootElement;
        Assert.Equal("active", metadata.GetProperty("state").GetString());
        Assert.Equal("personal", metadata.GetProperty("source").GetString());
        Assert.Equal("••••••••9876", metadata.GetProperty("maskedKey").GetString());
        Assert.Equal(plaintext, Assert.Single(verifier.Keys));

        var db = factory.CreateDbContext();
        var user = await db.Users.SingleAsync(row => row.Email == "key1@example.test", TestContext.Current.CancellationToken);
        using (ApiFactory.UserScope(user.Id))
        await using (var userDb = factory.CreateDbContextForUser(user.Id))
        {
            var row = await userDb.UserGeminiApiKeys.SingleAsync(TestContext.Current.CancellationToken);
            Assert.NotNull(row.Ciphertext);
            Assert.NotNull(row.Nonce);
            Assert.NotNull(row.Tag);
            Assert.Equal(4, row.KeyLast4!.Length);
            Assert.DoesNotContain(plaintext, Encoding.UTF8.GetString(row.Ciphertext!), StringComparison.Ordinal);
        }

        verifier.Result = new(InterviewCoach.Application.Settings.GeminiKeyVerificationKind.InvalidKey);
        var invalid = await ApiClient.SendAsync(client, HttpMethod.Put, "/api/v1/settings/gemini-key", token, new { apiKey = "AIza-other-0000" });
        Assert.Equal(422, (int)invalid.StatusCode);
        Assert.Equal("GEMINI_KEY_INVALID", (await ApiClient.ReadJson(invalid)).GetProperty("code").GetString());
        var stillActive = await ApiClient.ReadJson(await client.GetAsync("/api/v1/settings/gemini-key", TestContext.Current.CancellationToken));
        Assert.Equal("active", stillActive.GetProperty("state").GetString());
        Assert.Equal("••••••••9876", stillActive.GetProperty("maskedKey").GetString());

        var revoked = await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/settings/gemini-key", token, null);
        Assert.Equal(HttpStatusCode.NoContent, revoked.StatusCode);
        var afterRevoke = await ApiClient.ReadJson(await client.GetAsync("/api/v1/settings/gemini-key", TestContext.Current.CancellationToken));
        Assert.Equal("revoked", afterRevoke.GetProperty("state").GetString());
        Assert.Equal("••••••••9876", afterRevoke.GetProperty("maskedKey").GetString());
        var secondRevoke = await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/settings/gemini-key", token, null);
        Assert.Equal(HttpStatusCode.NoContent, secondRevoke.StatusCode);
        var forbiddenOwnerToggle = await ApiClient.SendAsync(client, HttpMethod.Put, "/api/v1/settings/gemini-key/app-managed", token, new { enabled = true });
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenOwnerToggle.StatusCode);
        Assert.Equal("OWNER_ONLY", (await ApiClient.ReadJson(forbiddenOwnerToggle)).GetProperty("code").GetString());

        var (owner, ownerToken) = await ApiClient.SignedInAsync(host);
        var ownerKey = await ApiClient.ReadJson(await owner.GetAsync("/api/v1/settings/gemini-key", TestContext.Current.CancellationToken));
        Assert.Equal("active", ownerKey.GetProperty("state").GetString());
        Assert.Equal("app_managed", ownerKey.GetProperty("source").GetString());
        Assert.Equal(JsonValueKind.Null, ownerKey.GetProperty("maskedKey").ValueKind);
        var ownerToggle = await ApiClient.SendAsync(owner, HttpMethod.Put, "/api/v1/settings/gemini-key/app-managed", ownerToken, new { enabled = false });
        Assert.Equal(HttpStatusCode.OK, ownerToggle.StatusCode);
        Assert.Equal("missing", (await ApiClient.ReadJson(ownerToggle)).GetProperty("state").GetString());
    }

    [Fact]
    public async Task Tenant_isolation_export_and_account_deletion()
    {
        var logs = new CapturingLoggerProvider();
        var storage = new InMemoryDocumentStorage();
        using var host = factory.WithDocumentFakes(new FakeAiProvider(), storage).WithWebHostBuilder(builder =>
            builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: "iso-a@example.test");
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: "iso-b@example.test");
        Guid userAId;
        Guid userBId;
        await using (var lookup = factory.CreateDbContext())
        {
            userAId = await lookup.Users.Where(row => row.Email == "iso-a@example.test").Select(row => row.Id).SingleAsync(TestContext.Current.CancellationToken);
            userBId = await lookup.Users.Where(row => row.Email == "iso-b@example.test").Select(row => row.Id).SingleAsync(TestContext.Current.CancellationToken);
        }

        var created = await ApiClient.SendAsync(clientA, HttpMethod.Post, "/api/v1/job-descriptions", tokenA,
            new { text = "Private job description for user A." });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await ApiClient.ReadJson(created)).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(
            clientA,
            HttpMethod.Put,
            "/api/v1/interview-drill-progress/ai-engineer/ai-rag-retrieval-quality",
            tokenA,
            new { rating = "solid" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(
            clientB,
            HttpMethod.Put,
            "/api/v1/interview-drill-progress/engineering-manager/em-delivery-risk",
            tokenB,
            new { rating = "strong" })).StatusCode);
        var seededAt = DateTimeOffset.UtcNow;
        using (ApiFactory.UserScope(userAId))
        await using (var seededA = factory.CreateDbContextForUser(userAId))
        {
            seededA.ReviewCompletions.AddRange(
                new ReviewCompletion
                {
                    Id = Guid.NewGuid(),
                    Source = "learning_plan",
                    ItemKey = "11111111-1111-1111-1111-111111111111",
                    CompletedAt = seededAt,
                    NextReviewAt = seededAt.AddDays(1),
                },
                new ReviewCompletion
                {
                    Id = Guid.NewGuid(),
                    Source = "drill",
                    ItemKey = "dotnet-backend-engineer:dotnet-async-threadpool",
                    CompletedAt = seededAt,
                    NextReviewAt = seededAt.AddDays(2),
                },
                new ReviewCompletion
                {
                    Id = Guid.NewGuid(),
                    Source = "drill",
                    ItemKey = "ai-engineer:ai-rag-retrieval-quality",
                    CompletedAt = seededAt,
                    NextReviewAt = seededAt.AddDays(2),
                });
            seededA.PrepBankProgress.AddRange(
                new PrepBankProgress
                {
                    Id = Guid.NewGuid(),
                    ProfileKey = "dotnet-backend-engineer",
                    ProfileVersion = 3,
                    QuestionId = "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
                    CompetencyKey = "dotnet.csharp-type-system",
                    Rating = PrepBankRatings.NeedsPractice,
                    AnswerDraft = "User A draft",
                    Saved = true,
                    RatedAt = seededAt,
                    CreatedAt = seededAt,
                    UpdatedAt = seededAt,
                },
                new PrepBankProgress
                {
                    Id = Guid.NewGuid(),
                    ProfileKey = "ai-engineer",
                    ProfileVersion = 2,
                    QuestionId = "ai-engineer:ai.llm-mechanics:junior:1",
                    CompetencyKey = "ai.llm-mechanics",
                    Rating = PrepBankRatings.GotIt,
                    AnswerDraft = "User A AI draft",
                    Saved = false,
                    RatedAt = seededAt,
                    CreatedAt = seededAt,
                    UpdatedAt = seededAt,
                });
            await seededA.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using (ApiFactory.UserScope(userBId))
        await using (var seededB = factory.CreateDbContextForUser(userBId))
        {
            seededB.ReviewCompletions.Add(new ReviewCompletion
            {
                Id = Guid.NewGuid(),
                Source = "drill",
                ItemKey = "engineering-manager:em-delivery-risk",
                CompletedAt = seededAt,
                NextReviewAt = seededAt.AddDays(2),
            });
            seededB.PrepBankProgress.Add(new PrepBankProgress
            {
                Id = Guid.NewGuid(),
                ProfileKey = "dotnet-backend-engineer",
                ProfileVersion = 3,
                QuestionId = "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
                CompetencyKey = "dotnet.csharp-type-system",
                Rating = PrepBankRatings.GotIt,
                AnswerDraft = "User B draft",
                Saved = false,
                RatedAt = seededAt,
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            });
            await seededB.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var listA = await ApiClient.ReadJson(await clientA.GetAsync("/api/v1/job-descriptions", TestContext.Current.CancellationToken));
        Assert.Equal(1, listA.GetArrayLength());
        var listB = await ApiClient.ReadJson(await clientB.GetAsync("/api/v1/job-descriptions", TestContext.Current.CancellationToken));
        Assert.Equal(0, listB.GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.GetAsync($"/api/v1/job-descriptions/{id}", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ApiClient.SendAsync(clientB, HttpMethod.Put, $"/api/v1/job-descriptions/{id}", tokenB,
            new { title = "Hijacked" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ApiClient.SendAsync(clientB, HttpMethod.Delete, $"/api/v1/job-descriptions/{id}", tokenB, new { })).StatusCode);

        var export = await clientA.GetAsync("/api/v1/account/export", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        Assert.Equal("no-store", export.Headers.CacheControl?.ToString().Split(',')[0].Trim());
        Assert.Contains("interview-coach-export.json", export.Content.Headers.ContentDisposition?.FileName ?? string.Empty);
        var exportText = await export.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("Private job description for user A.", exportText, StringComparison.Ordinal);
        Assert.Contains("interviewDrillProgress", exportText, StringComparison.Ordinal);
        Assert.Contains("ai-rag-retrieval-quality", exportText, StringComparison.Ordinal);
        Assert.DoesNotContain("em-delivery-risk", exportText, StringComparison.Ordinal);
        var drillProgressIndex = exportText.IndexOf("\"interviewDrillProgress\"", StringComparison.Ordinal);
        var prepBankProgressIndex = exportText.IndexOf("\"prepBankProgress\"", StringComparison.Ordinal);
        var completionsIndex = exportText.IndexOf("\"reviewCompletions\"", StringComparison.Ordinal);
        var ledgerIndex = exportText.IndexOf("\"usageLedger\"", StringComparison.Ordinal);
        Assert.True(drillProgressIndex >= 0 && prepBankProgressIndex > drillProgressIndex
            && completionsIndex > prepBankProgressIndex && ledgerIndex > completionsIndex);
        Assert.Contains("User A draft", exportText, StringComparison.Ordinal);
        Assert.DoesNotContain("User B draft", exportText, StringComparison.Ordinal);
        var prepBankRowsA = JsonDocument.Parse(exportText).RootElement
            .GetProperty("prepBankProgress").EnumerateArray().ToList();
        Assert.Equal(
            [
                "ai-engineer:ai.llm-mechanics:junior:1",
                "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
            ],
            prepBankRowsA.Select(row => row.GetProperty("questionId").GetString()).ToList());
        Assert.Equal("User A AI draft", prepBankRowsA[0].GetProperty("answerDraft").GetString());
        Assert.Equal("User A draft", prepBankRowsA[1].GetProperty("answerDraft").GetString());
        var exportAJson = JsonDocument.Parse(exportText).RootElement;
        var completionRowsA = exportAJson.GetProperty("reviewCompletions").EnumerateArray().ToList();
        Assert.Equal(3, completionRowsA.Count);
        Assert.Equal(
            ["drill", "drill", "learning_plan"],
            completionRowsA.Select(row => row.GetProperty("source").GetString()).ToList());
        Assert.Equal(
            [
                "ai-engineer:ai-rag-retrieval-quality",
                "dotnet-backend-engineer:dotnet-async-threadpool",
                "11111111-1111-1111-1111-111111111111",
            ],
            completionRowsA.Select(row => row.GetProperty("itemKey").GetString()).ToList());
        Assert.DoesNotContain("engineering-manager:em-delivery-risk", exportText, StringComparison.Ordinal);
        var exportB = await clientB.GetAsync("/api/v1/account/export", TestContext.Current.CancellationToken);
        var exportBText = await exportB.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain("Private job description for user A.", exportBText, StringComparison.Ordinal);
        Assert.Contains("em-delivery-risk", exportBText, StringComparison.Ordinal);
        Assert.DoesNotContain("ai-rag-retrieval-quality", exportBText, StringComparison.Ordinal);
        Assert.DoesNotContain("11111111-1111-1111-1111-111111111111", exportBText, StringComparison.Ordinal);
        var exportBJson = JsonDocument.Parse(exportBText).RootElement;
        var prepBankRowsB = exportBJson.GetProperty("prepBankProgress").EnumerateArray().ToList();
        var prepBankRowB = Assert.Single(prepBankRowsB);
        Assert.Equal("User B draft", prepBankRowB.GetProperty("answerDraft").GetString());
        Assert.DoesNotContain("User A draft", exportBText, StringComparison.Ordinal);
        var completionRowsB = exportBJson
            .GetProperty("reviewCompletions").EnumerateArray().ToList();
        var completionRowB = Assert.Single(completionRowsB);
        Assert.Equal("drill", completionRowB.GetProperty("source").GetString());
        Assert.Equal("engineering-manager:em-delivery-risk", completionRowB.GetProperty("itemKey").GetString());

        var wrongConfirm = await ApiClient.SendAsync(clientB, HttpMethod.Delete, "/api/v1/account", tokenB, new { confirm = "delete" });
        Assert.Equal(HttpStatusCode.BadRequest, wrongConfirm.StatusCode);
        Assert.Equal("CONFIRMATION_REQUIRED", (await ApiClient.ReadJson(wrongConfirm)).GetProperty("code").GetString());

        var deletedB = await ApiClient.SendAsync(clientB, HttpMethod.Delete, "/api/v1/account", tokenB, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deletedB.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await clientB.GetAsync("/api/v1/account/export", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await clientA.GetAsync($"/api/v1/job-descriptions/{id}", TestContext.Current.CancellationToken)).StatusCode);
        Assert.DoesNotContain(logs.Messages, message => message.Contains("Private job description for user A.", StringComparison.Ordinal));

        using (ApiFactory.UserScope(userAId))
        await using (var dbA = factory.CreateDbContextForUser(userAId))
        {
            Assert.Equal(1, await dbA.InterviewDrillProgress.CountAsync(TestContext.Current.CancellationToken));
            Assert.Equal(2, await dbA.PrepBankProgress.CountAsync(TestContext.Current.CancellationToken));
            Assert.Equal(3, await dbA.ReviewCompletions.CountAsync(TestContext.Current.CancellationToken));
        }

        using (ApiFactory.UserScope(userBId))
        await using (var dbB = factory.CreateDbContextForUser(userBId))
        {
            Assert.Equal(0, await dbB.InterviewDrillProgress.CountAsync(TestContext.Current.CancellationToken));
            Assert.Equal(0, await dbB.PrepBankProgress.CountAsync(TestContext.Current.CancellationToken));
            Assert.Equal(0, await dbB.ReviewCompletions.CountAsync(TestContext.Current.CancellationToken));
        }

        await using var verify = factory.CreateDbContext();
        Assert.False(await verify.Users.AnyAsync(row => row.Email == "iso-b@example.test", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Fresh_user_account_deletion_cascades_drill_progress()
    {
        using var host = factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage());
        var email = $"drills-account-{Guid.NewGuid():N}@example.test";
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            "/api/v1/interview-drill-progress/ai-engineer/ai-rag-retrieval-quality",
            token,
            new { rating = "solid" })).StatusCode);

        Guid userId;
        await using (var db = factory.CreateDbContext())
        {
            userId = await db.Users.Where(row => row.Email == email).Select(row => row.Id).SingleAsync(TestContext.Current.CancellationToken);
        }

        using (ApiFactory.UserScope(userId))
        await using (var seeded = factory.CreateDbContextForUser(userId))
        {
            Assert.Equal(1, await seeded.InterviewDrillProgress.CountAsync(TestContext.Current.CancellationToken));
            var profile = await seeded.CareerProfiles.SingleAsync(
                row => row.ProfileKey == "dotnet-backend-engineer", TestContext.Current.CancellationToken);
            var version = await seeded.CareerProfileVersions.FirstAsync(
                row => row.CareerProfileId == profile.Id, TestContext.Current.CancellationToken);
            var now = DateTimeOffset.UtcNow;
            var interview = new InterviewCoach.Domain.Interviews.Interview
            {
                Id = Guid.NewGuid(),
                Status = InterviewCoach.Domain.Interviews.InterviewStatuses.Ready,
                CareerProfileKey = profile.ProfileKey,
                CareerProfileId = profile.Id,
                CareerProfileVersionId = version.Id,
                ProfileVersionNumber = version.VersionNumber,
                RubricVersion = version.RubricVersion,
                Mode = InterviewCoach.Domain.Interviews.InterviewModes.Learning,
                Channel = InterviewCoach.Domain.Interviews.InterviewChannels.Text,
                TargetLevel = InterviewCoach.Domain.Interviews.InterviewTargetLevels.Mid,
                StartingLevel = InterviewCoach.Domain.Interviews.InterviewTargetLevels.Mid,
                TargetRoleTitle = "Engineer",
                DurationLimitMinutes = 30,
                Plan = "{}",
                LastCheckpointAt = now,
                CreatedAt = now,
                UpdatedAt = now,
            };
            seeded.Interviews.Add(interview);
            var turn = new InterviewCoach.Domain.Interviews.InterviewTurn
            {
                Id = Guid.NewGuid(),
                InterviewId = interview.Id,
                Sequence = 1,
                Question = "Question?",
                CompetencyKey = "c",
                QuestionType = "concept",
                CreatedAt = now,
            };
            seeded.InterviewTurns.Add(turn);
            seeded.InterviewTurnHints.Add(new InterviewCoach.Domain.Interviews.InterviewTurnHint
            {
                Id = Guid.NewGuid(),
                InterviewId = interview.Id,
                TurnId = turn.Id,
                HintId = Guid.NewGuid(),
                Level = 1,
                Text = "A saved hint.",
                PromptVersion = "interview-hint-1",
                ModelId = "test-economy",
                CreatedAt = now,
            });
            await seeded.SaveChangesAsync(TestContext.Current.CancellationToken);
            Assert.Equal(1, await seeded.InterviewTurnHints.CountAsync(TestContext.Current.CancellationToken));
        }

        var deleted = await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/account", token, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using (ApiFactory.UserScope(userId))
        await using (var check = factory.CreateDbContextForUser(userId))
        {
            Assert.Equal(0, await check.InterviewDrillProgress.CountAsync(TestContext.Current.CancellationToken));
            Assert.Equal(0, await check.InterviewTurnHints.CountAsync(TestContext.Current.CancellationToken));
        }
    }

    [Fact]
    public async Task Delete_all_is_user_scoped_and_clears_selections_key_and_onboarding()
    {
        var verifier = new FakeGeminiKeyVerifier();
        using var host = factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage())
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IGeminiKeyVerifier>();
                services.AddSingleton<IGeminiKeyVerifier>(verifier);
            }));
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: "reset-a@example.test");
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: "reset-b@example.test");

        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(clientA, HttpMethod.Put, "/api/v1/settings/gemini-key", tokenA,
            new { apiKey = "AIza-reset-a-1234" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(clientB, HttpMethod.Put, "/api/v1/settings/gemini-key", tokenB,
            new { apiKey = "AIza-reset-b-5678" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(clientA, HttpMethod.Put, "/api/v1/career-profile-selections", tokenA,
            new { profileKeys = new[] { "dotnet-backend-engineer" }, primaryProfileKey = "dotnet-backend-engineer" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(clientB, HttpMethod.Put, "/api/v1/career-profile-selections", tokenB,
            new { profileKeys = new[] { "ai-engineer" }, primaryProfileKey = "ai-engineer" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await ApiClient.SendAsync(clientA, HttpMethod.Post, "/api/v1/job-descriptions", tokenA,
            new { text = "User A private job description." })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await ApiClient.SendAsync(clientB, HttpMethod.Post, "/api/v1/job-descriptions", tokenB,
            new { text = "User B private job description." })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(clientA, HttpMethod.Put,
            "/api/v1/prep-bank-progress/dotnet-backend-engineer/dotnet-backend-engineer%3Adotnet.csharp-type-system%3Ajunior%3A1",
            tokenA, new { rating = "got-it", answerDraft = "Reset A draft", saved = true })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(clientB, HttpMethod.Put,
            "/api/v1/prep-bank-progress/ai-engineer/ai-engineer%3Aai.llm-mechanics%3Ajunior%3A1",
            tokenB, new { rating = "needs-practice", answerDraft = "Kept B draft", saved = false })).StatusCode);

        var deleted = await ApiClient.SendAsync(clientA, HttpMethod.Delete, "/api/v1/data", tokenA, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        await using var db = factory.CreateDbContext();
        var userA = await db.Users.SingleAsync(row => row.Email == "reset-a@example.test", TestContext.Current.CancellationToken);
        var userB = await db.Users.SingleAsync(row => row.Email == "reset-b@example.test", TestContext.Current.CancellationToken);
        Assert.Null(userA.OnboardingCompletedAt);
        Assert.False(userA.AppManagedKeyEnabled);
        Assert.NotNull(userB.OnboardingCompletedAt);

        using (ApiFactory.UserScope(userA.Id))
        await using (var dbA = factory.CreateDbContextForUser(userA.Id))
        {
            Assert.False(await dbA.UserGeminiApiKeys.AnyAsync(TestContext.Current.CancellationToken));
            Assert.False(await dbA.UserCareerProfiles.AnyAsync(TestContext.Current.CancellationToken));
            Assert.False(await dbA.JobDescriptions.AnyAsync(TestContext.Current.CancellationToken));
            Assert.False(await dbA.PrepBankProgress.AnyAsync(TestContext.Current.CancellationToken));
        }

        using (ApiFactory.UserScope(userB.Id))
        await using (var dbB = factory.CreateDbContextForUser(userB.Id))
        {
            Assert.Equal("active", (await dbB.UserGeminiApiKeys.SingleAsync(TestContext.Current.CancellationToken)).Status);
            Assert.Single(await dbB.UserCareerProfiles.ToListAsync(TestContext.Current.CancellationToken));
            Assert.Single(await dbB.JobDescriptions.ToListAsync(TestContext.Current.CancellationToken));
            Assert.Single(await dbB.PrepBankProgress.ToListAsync(TestContext.Current.CancellationToken));
        }

        var onboardingA = await ApiClient.ReadJson(await clientA.GetAsync("/api/v1/onboarding", TestContext.Current.CancellationToken));
        Assert.Equal("profile", onboardingA.GetProperty("currentStep").GetString());
        Assert.Equal(JsonValueKind.Null, onboardingA.GetProperty("completedAt").ValueKind);
        Assert.Equal("missing", (await ApiClient.ReadJson(await clientA.GetAsync("/api/v1/settings/gemini-key", TestContext.Current.CancellationToken))).GetProperty("state").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await clientA.GetAsync("/api/v1/interviews", TestContext.Current.CancellationToken)).StatusCode);
        var blockedDocuments = await clientA.GetAsync("/api/v1/job-descriptions", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, blockedDocuments.StatusCode);
        Assert.Equal("ONBOARDING_REQUIRED", (await ApiClient.ReadJson(blockedDocuments)).GetProperty("code").GetString());
        var listB = await ApiClient.ReadJson(await clientB.GetAsync("/api/v1/job-descriptions", TestContext.Current.CancellationToken));
        Assert.Equal(1, listB.GetArrayLength());
    }
}
