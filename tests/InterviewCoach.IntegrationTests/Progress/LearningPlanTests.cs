using System.Net;
using System.Text.Json;
using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Domain.Coding;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.Progress;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using InterviewCoach.IntegrationTests.Interviews;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Progress;

[Collection("api")]
public sealed class LearningPlanTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private const string Dotnet = "dotnet-backend-engineer";

    private const string Ai = "ai-engineer";

    private static readonly DateTimeOffset Base = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Learning_plan_routes_require_auth_and_mutations_require_antiforgery()
    {
        using var host = Factory.WithConfig();
        var itemId = Guid.NewGuid();
        using (var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        }))
        {
            Assert.Equal(
                HttpStatusCode.Unauthorized,
                (await anonymous.GetAsync($"/api/v1/learning-plan?careerProfileKey={Dotnet}", Ct)).StatusCode);
            var sync = await ApiClient.SendAsync(
                anonymous,
                HttpMethod.Post,
                $"/api/v1/learning-plan/sync?careerProfileKey={Dotnet}",
                null,
                null);
            var complete = await ApiClient.SendAsync(
                anonymous,
                HttpMethod.Post,
                $"/api/v1/learning-plan/items/{itemId}/complete?careerProfileKey={Dotnet}",
                null,
                null);
            Assert.Equal(HttpStatusCode.Unauthorized, sync.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, complete.StatusCode);
        }

        var (client, token) = await ApiClient.SignedInAsync(host);
        var withoutTokenSync = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/learning-plan/sync?careerProfileKey={Dotnet}",
            null,
            null);
        var withoutTokenComplete = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/learning-plan/items/{itemId}/complete?careerProfileKey={Dotnet}",
            null,
            null);

        Assert.Equal(HttpStatusCode.BadRequest, withoutTokenSync.StatusCode);
        Assert.Equal("application/problem+json", withoutTokenSync.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.BadRequest, withoutTokenComplete.StatusCode);
        Assert.Equal("application/problem+json", withoutTokenComplete.Content.Headers.ContentType?.MediaType);
        Assert.NotEqual(0, token.Length);
    }

    [Fact]
    public async Task Profile_key_is_validated_and_unknown_profile_or_item_is_404()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        await AssertValidationAsync(
            await client.GetAsync("/api/v1/learning-plan", Ct),
            "careerProfileKey",
            "Choose a career profile.");
        await AssertValidationAsync(
            await client.GetAsync("/api/v1/learning-plan?careerProfileKey=%20%20", Ct),
            "careerProfileKey",
            "Choose a career profile.");
        await AssertProblemAsync(
            await client.GetAsync("/api/v1/learning-plan?careerProfileKey=no-such-profile", Ct),
            HttpStatusCode.NotFound,
            "CAREER_PROFILE_NOT_FOUND",
            "Career Profile not found.");

        await AssertValidationAsync(
            await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/learning-plan/sync", token, null),
            "careerProfileKey",
            "Choose a career profile.");
        await AssertProblemAsync(
            await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                "/api/v1/learning-plan/sync?careerProfileKey=no-such-profile",
                token,
                null),
            HttpStatusCode.NotFound,
            "CAREER_PROFILE_NOT_FOUND",
            "Career Profile not found.");

        await AssertValidationAsync(
            await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                $"/api/v1/learning-plan/items/{Guid.NewGuid()}/complete",
                token,
                null),
            "careerProfileKey",
            "Choose a career profile.");
        await AssertProblemAsync(
            await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                $"/api/v1/learning-plan/items/{Guid.NewGuid()}/complete?careerProfileKey=no-such-profile",
                token,
                null),
            HttpStatusCode.NotFound,
            "CAREER_PROFILE_NOT_FOUND",
            "Career Profile not found.");
        await AssertProblemAsync(
            await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                $"/api/v1/learning-plan/items/{Guid.NewGuid()}/complete?careerProfileKey={Dotnet}",
                token,
                null),
            HttpStatusCode.NotFound,
            "LEARNING_PLAN_ITEM_NOT_FOUND",
            "Learning plan item not found.");
    }

    [Fact]
    public async Task Sync_saves_top_priorities_idempotently_and_completed_frees_the_next_wave()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);

        var first = await PostPlanAsync(client, token, $"/api/v1/learning-plan/sync?careerProfileKey={Dotnet}");
        var firstItems = first.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(3, firstItems.Count);
        Assert.Equal(
            ["dotnet.async-concurrency", "dotnet.messaging-async-workflows", "dotnet.consistency-idempotency"],
            firstItems.Select(item => item.GetProperty("competencyKey").GetString()).ToArray());
        Assert.All(firstItems, item =>
        {
            Assert.Equal("not_started", item.GetProperty("mastery").GetString());
            Assert.Equal(0, item.GetProperty("evidenceCount").GetInt32());
            Assert.False(item.GetProperty("reviewDue").GetBoolean());
        });
        Assert.Equal(
            firstItems.Select(item => item.GetProperty("competencyKey").GetString()).ToArray(),
            first.GetProperty("suggested").EnumerateArray()
                .Select(item => item.GetProperty("competencyKey").GetString())
                .ToArray());
        Assert.Equal(0, first.GetProperty("completedCount").GetInt32());
        var firstIds = firstItems.Select(item => item.GetProperty("id").GetGuid()).ToList();

        var second = await PostPlanAsync(client, token, $"/api/v1/learning-plan/sync?careerProfileKey={Dotnet}");
        Assert.Equal(
            firstIds,
            second.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToList());
        await using (var db = Factory.CreateDbContext())
        {
            Assert.Equal(3, await db.LearningPlanItems.CountAsync(Ct));
        }

        var completed = await PostPlanAsync(
            client,
            token,
            $"/api/v1/learning-plan/items/{firstIds[0]}/complete?careerProfileKey={Dotnet}");
        Assert.Equal(1, completed.GetProperty("completedCount").GetInt32());
        Assert.Equal(2, completed.GetProperty("items").GetArrayLength());
        var alreadyCompleted = await PostPlanAsync(
            client,
            token,
            $"/api/v1/learning-plan/items/{firstIds[0]}/complete?careerProfileKey={Dotnet}");
        Assert.Equal(1, alreadyCompleted.GetProperty("completedCount").GetInt32());
        Assert.Equal(2, alreadyCompleted.GetProperty("items").GetArrayLength());

        var afterCompletion = await PostPlanAsync(
            client,
            token,
            $"/api/v1/learning-plan/sync?careerProfileKey={Dotnet}");
        var nextWave = afterCompletion.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(3, nextWave.Count);
        Assert.Equal(
            ["dotnet.messaging-async-workflows", "dotnet.consistency-idempotency", "dotnet.csharp-type-system"],
            nextWave.Select(item => item.GetProperty("competencyKey").GetString()).ToArray());
        Assert.Equal(1, afterCompletion.GetProperty("completedCount").GetInt32());
        Assert.Equal(
            ["dotnet.messaging-async-workflows", "dotnet.consistency-idempotency", "dotnet.csharp-type-system"],
            afterCompletion.GetProperty("suggested").EnumerateArray()
                .Select(item => item.GetProperty("competencyKey").GetString())
                .ToArray());
        await using (var db = Factory.CreateDbContext())
        {
            Assert.Equal(4, await db.LearningPlanItems.CountAsync(Ct));
            var row = await db.LearningPlanItems.AsNoTracking().SingleAsync(item => item.Id == firstIds[0], Ct);
            Assert.Equal("completed", row.Status);
            Assert.NotNull(row.CompletedAt);
            Assert.Equal(1, await db.LearningPlanItems.CountAsync(
                item => item.CompetencyKey == "dotnet.async-concurrency" && item.Status == "completed",
                Ct));
        }
    }

    [Fact]
    public async Task Complete_rejects_another_profiles_item()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var synced = await PostPlanAsync(client, token, $"/api/v1/learning-plan/sync?careerProfileKey={Dotnet}");
        var itemId = synced.GetProperty("items")[0].GetProperty("id").GetGuid();

        await AssertProblemAsync(
            await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                $"/api/v1/learning-plan/items/{itemId}/complete?careerProfileKey={Ai}",
                token,
                null),
            HttpStatusCode.NotFound,
            "LEARNING_PLAN_ITEM_NOT_FOUND",
            "Learning plan item not found.");
    }

    [Fact]
    public async Task Items_order_by_review_due_mastery_score_coverage_and_sort_order()
    {
        await using (var db = Factory.CreateDbContext())
        {
            var (profile, version) = await ProfileAsync(db, Dotnet);
            var now = DateTimeOffset.UtcNow;
            var (interviewId, turnId) = await SeedSourceInterviewAsync(db, Dotnet, "dotnet.async-concurrency", now.AddDays(-10));
            var scoreJson = EvaluationJson(8);
            await SeedDrillAsync(db, profile, version, interviewId, turnId, "async drill 1", "dotnet.async-concurrency", now.AddDays(-10), scoreJson);
            await SeedDrillAsync(db, profile, version, interviewId, turnId, "async drill 2", "dotnet.async-concurrency", now.AddDays(-9), scoreJson);
            db.CodingAttempts.Add(new CodingAttempt
            {
                Id = Guid.NewGuid(),
                ChallengeKey = "retry-delays",
                Language = "csharp",
                CareerProfileKey = Dotnet,
                Code = "class Solution {}",
                Status = "passed",
                PassedTests = 4,
                TotalTests = 4,
                Result = "{}",
                CreatedAt = now,
            });
            foreach (var key in new[]
            {
                "dotnet.async-concurrency",
                "dotnet.csharp-type-system",
                "dotnet.memory-gc",
                "dotnet.authn-authz",
                "dotnet.performance-reliability",
            })
            {
                db.LearningPlanItems.Add(new LearningPlanItem
                {
                    Id = Guid.NewGuid(),
                    CareerProfileId = profile.Id,
                    CompetencyKey = key,
                    Status = "active",
                    CreatedAt = now,
                    UpdatedAt = now,
                });
            }

            await db.SaveChangesAsync(Ct);
        }

        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);
        var plan = await GetPlanAsync(client, Dotnet);
        var items = plan.GetProperty("items").EnumerateArray().ToList();

        Assert.Equal(
            [
                "dotnet.async-concurrency",
                "dotnet.csharp-type-system",
                "dotnet.memory-gc",
                "dotnet.authn-authz",
                "dotnet.performance-reliability",
            ],
            items.Select(item => item.GetProperty("competencyKey").GetString()).ToArray());
        Assert.True(items[0].GetProperty("reviewDue").GetBoolean());
        Assert.Equal(80, items[0].GetProperty("masteryScore").GetInt32());
        Assert.Equal(2, items[0].GetProperty("drillEvidenceCount").GetInt32());
        Assert.Equal("proficient", items[0].GetProperty("mastery").GetString());
        Assert.Equal(JsonValueKind.Null, items[1].GetProperty("masteryScore").ValueKind);
        Assert.Equal(100, items[4].GetProperty("masteryScore").GetInt32());
        Assert.Equal("developing", items[4].GetProperty("mastery").GetString());
        Assert.False(items[4].GetProperty("reviewDue").GetBoolean());
    }

    [Fact]
    public async Task Stale_plan_items_are_hidden_and_not_counted()
    {
        await using (var db = Factory.CreateDbContext())
        {
            var (profile, _) = await ProfileAsync(db, Dotnet);
            var now = DateTimeOffset.UtcNow;
            db.LearningPlanItems.AddRange(
                new LearningPlanItem
                {
                    Id = Guid.NewGuid(),
                    CareerProfileId = profile.Id,
                    CompetencyKey = "dotnet.removed-key",
                    Status = "active",
                    CreatedAt = now,
                    UpdatedAt = now,
                },
                new LearningPlanItem
                {
                    Id = Guid.NewGuid(),
                    CareerProfileId = profile.Id,
                    CompetencyKey = "dotnet.removed-completed",
                    Status = "completed",
                    CreatedAt = now,
                    UpdatedAt = now,
                    CompletedAt = now,
                },
                new LearningPlanItem
                {
                    Id = Guid.NewGuid(),
                    CareerProfileId = profile.Id,
                    CompetencyKey = "dotnet.async-concurrency",
                    Status = "active",
                    CreatedAt = now,
                    UpdatedAt = now,
                });
            await db.SaveChangesAsync(Ct);
        }

        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);
        var plan = await GetPlanAsync(client, Dotnet);

        var item = Assert.Single(plan.GetProperty("items").EnumerateArray());
        Assert.Equal("dotnet.async-concurrency", item.GetProperty("competencyKey").GetString());
        Assert.Equal(0, plan.GetProperty("completedCount").GetInt32());
    }

    [Fact]
    public async Task Mastery_aggregates_evidence_and_ignores_unmatched_or_invalid_drills()
    {
        await using (var db = Factory.CreateDbContext())
        {
            var (profile, version) = await ProfileAsync(db, Dotnet);
            var (interviewId, turnId) = await SeedSourceInterviewAsync(db, Dotnet, "dotnet.async-concurrency", Base);
            db.AnswerEvaluations.Add(new AnswerEvaluation
            {
                Id = Guid.NewGuid(),
                InterviewId = interviewId,
                TurnId = turnId,
                JudgedLevel = "mid",
                RubricVersion = version.RubricVersion,
                Scores = EvaluationJson(8),
                ModelId = "test-reasoning",
                PromptVersion = "answer-eval-5",
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            await SeedDrillAsync(
                db,
                profile,
                version,
                interviewId,
                turnId,
                "Direct async drill.",
                "dotnet.async-concurrency",
                Base.AddHours(2),
                EvaluationJson(6));
            await SeedDrillAsync(
                db,
                profile,
                version,
                interviewId,
                turnId,
                "How do you handle async retries and cancellation?",
                "prep-brief",
                Base.AddHours(1),
                EvaluationJson(7));
            await SeedDrillAsync(
                db,
                profile,
                version,
                interviewId,
                turnId,
                "Tell me about a conflict.",
                "prep-brief",
                Base.AddHours(4),
                EvaluationJson(9));
            await SeedDrillAsync(
                db,
                profile,
                version,
                interviewId,
                turnId,
                "Wrong shape evaluation.",
                "dotnet.async-concurrency",
                Base.AddHours(5),
                "[]");
            await SeedDrillAsync(
                db,
                profile,
                version,
                interviewId,
                turnId,
                "Missing dimensions evaluation.",
                "dotnet.async-concurrency",
                Base.AddHours(5).AddMinutes(30),
                "{}");
            await SeedDrillAsync(
                db,
                profile,
                version,
                interviewId,
                turnId,
                "Null dimensions evaluation.",
                "dotnet.async-concurrency",
                Base.AddHours(6),
                """{"dimensions":[{"key":"technical_accuracy","score":null,"assessed":false,"evidence":""}]}""");
            db.CodingAttempts.AddRange(
                new CodingAttempt
                {
                    Id = Guid.NewGuid(),
                    ChallengeKey = "retry-delays",
                    Language = "csharp",
                    CareerProfileKey = Dotnet,
                    Code = "class Solution {}",
                    Status = "failed",
                    PassedTests = 3,
                    TotalTests = 4,
                    Result = "{}",
                    CreatedAt = Base.AddHours(5),
                },
                new CodingAttempt
                {
                    Id = Guid.NewGuid(),
                    ChallengeKey = "unknown-challenge",
                    Language = "csharp",
                    CareerProfileKey = Dotnet,
                    Code = "class Solution {}",
                    Status = "passed",
                    PassedTests = 4,
                    TotalTests = 4,
                    Result = "{}",
                    CreatedAt = Base.AddHours(7),
                });
            db.LearningPlanItems.AddRange(
                new LearningPlanItem
                {
                    Id = Guid.NewGuid(),
                    CareerProfileId = profile.Id,
                    CompetencyKey = "dotnet.async-concurrency",
                    Status = "active",
                    CreatedAt = Base,
                    UpdatedAt = Base,
                },
                new LearningPlanItem
                {
                    Id = Guid.NewGuid(),
                    CareerProfileId = profile.Id,
                    CompetencyKey = "dotnet.performance-reliability",
                    Status = "active",
                    CreatedAt = Base,
                    UpdatedAt = Base,
                });
            await db.SaveChangesAsync(Ct);
        }

        using var host = Factory.WithConfig();
        var (client, _) = await ApiClient.SignedInAsync(host);
        var plan = await GetPlanAsync(client, Dotnet);
        var items = plan.GetProperty("items").EnumerateArray()
            .ToDictionary(item => item.GetProperty("competencyKey").GetString()!, item => item.Clone());

        var asyncItem = items["dotnet.async-concurrency"];
        Assert.Equal("proficient", asyncItem.GetProperty("mastery").GetString());
        Assert.Equal(70, asyncItem.GetProperty("masteryScore").GetInt32());
        Assert.Equal(3, asyncItem.GetProperty("evidenceCount").GetInt32());
        Assert.Equal(1, asyncItem.GetProperty("interviewEvidenceCount").GetInt32());
        Assert.Equal(2, asyncItem.GetProperty("drillEvidenceCount").GetInt32());
        Assert.Equal(0, asyncItem.GetProperty("codingEvidenceCount").GetInt32());
        Assert.Equal(Base.AddHours(2), asyncItem.GetProperty("lastPracticedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddHours(2).AddDays(7), asyncItem.GetProperty("nextReviewAt").GetDateTimeOffset());

        var reliabilityItem = items["dotnet.performance-reliability"];
        Assert.Equal("developing", reliabilityItem.GetProperty("mastery").GetString());
        Assert.Equal(75, reliabilityItem.GetProperty("masteryScore").GetInt32());
        Assert.Equal(1, reliabilityItem.GetProperty("evidenceCount").GetInt32());
        Assert.Equal(0, reliabilityItem.GetProperty("interviewEvidenceCount").GetInt32());
        Assert.Equal(0, reliabilityItem.GetProperty("drillEvidenceCount").GetInt32());
        Assert.Equal(1, reliabilityItem.GetProperty("codingEvidenceCount").GetInt32());
        Assert.Equal(Base.AddHours(5), reliabilityItem.GetProperty("lastPracticedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddHours(5).AddDays(1), reliabilityItem.GetProperty("nextReviewAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Review_completion_timing_moves_next_review_without_changing_mastery()
    {
        using var host = Factory.WithConfig();
        var email = $"learning-plan-completion-{Guid.NewGuid():N}@example.test";
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        using var lookup = Factory.CreateDbContext();
        var userId = await lookup.Users.Where(row => row.Email == email).Select(row => row.Id).SingleAsync(Ct);
        var itemId = Guid.NewGuid();
        var nowTicks = DateTimeOffset.UtcNow.Ticks;
        var completedAt = new DateTimeOffset(nowTicks - (nowTicks % TimeSpan.TicksPerMicrosecond), TimeSpan.Zero);
        using (ApiFactory.UserScope(userId))
        {
            await using var db = Factory.CreateDbContextForUser(userId);
            var (profile, version) = await ProfileAsync(db, Dotnet);
            var (interviewId1, turnId1) = await SeedSourceInterviewAsync(db, Dotnet, "dotnet.async-concurrency", Base);
            var (interviewId2, turnId2) = await SeedSourceInterviewAsync(db, Dotnet, "dotnet.async-concurrency", Base.AddHours(1));
            db.LearningPlanItems.Add(new LearningPlanItem
            {
                Id = itemId,
                CareerProfileId = profile.Id,
                CompetencyKey = "dotnet.async-concurrency",
                Status = "active",
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            db.AnswerEvaluations.AddRange(
                new AnswerEvaluation
                {
                    Id = Guid.NewGuid(),
                    InterviewId = interviewId1,
                    TurnId = turnId1,
                    JudgedLevel = "mid",
                    RubricVersion = version.RubricVersion,
                    Scores = EvaluationJson(8),
                    ModelId = "test-reasoning",
                    PromptVersion = "answer-eval-5",
                    CreatedAt = Base,
                    UpdatedAt = Base,
                },
                new AnswerEvaluation
                {
                    Id = Guid.NewGuid(),
                    InterviewId = interviewId2,
                    TurnId = turnId2,
                    JudgedLevel = "mid",
                    RubricVersion = version.RubricVersion,
                    Scores = EvaluationJson(8),
                    ModelId = "test-reasoning",
                    PromptVersion = "answer-eval-5",
                    CreatedAt = Base.AddHours(1),
                    UpdatedAt = Base.AddHours(1),
                });
            await db.SaveChangesAsync(Ct);
        }

        var baseline = (await GetPlanAsync(client, Dotnet)).GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == itemId).Clone();
        Assert.True(baseline.GetProperty("reviewDue").GetBoolean());
        Assert.Equal(Base.AddHours(1).AddDays(7), baseline.GetProperty("nextReviewAt").GetDateTimeOffset());

        using (ApiFactory.UserScope(userId))
        {
            await using var db = Factory.CreateDbContextForUser(userId);
            db.ReviewCompletions.Add(new ReviewCompletion
            {
                Id = Guid.NewGuid(),
                Source = "learning_plan",
                ItemKey = itemId.ToString("D").ToLowerInvariant(),
                CompletedAt = completedAt,
                NextReviewAt = completedAt.AddDays(7),
            });
            await db.SaveChangesAsync(Ct);
        }

        var afterCompletion = (await GetPlanAsync(client, Dotnet)).GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == itemId).Clone();
        Assert.Equal(completedAt.AddDays(7), afterCompletion.GetProperty("nextReviewAt").GetDateTimeOffset());
        Assert.False(afterCompletion.GetProperty("reviewDue").GetBoolean());
        Assert.Equal(baseline.GetProperty("mastery").GetString(), afterCompletion.GetProperty("mastery").GetString());
        Assert.Equal(baseline.GetProperty("masteryScore").GetInt32(), afterCompletion.GetProperty("masteryScore").GetInt32());
        Assert.Equal(baseline.GetProperty("evidenceCount").GetInt32(), afterCompletion.GetProperty("evidenceCount").GetInt32());
        Assert.Equal(
            baseline.GetProperty("lastPracticedAt").GetDateTimeOffset(),
            afterCompletion.GetProperty("lastPracticedAt").GetDateTimeOffset());
    }

    private static async Task<(CareerProfile Profile, CareerProfileVersion Version)> ProfileAsync(
        AppDbContext db,
        string profileKey)
    {
        var profile = await db.CareerProfiles.AsNoTracking().SingleAsync(row => row.ProfileKey == profileKey, Ct);
        var version = await db.CareerProfileVersions.AsNoTracking().SingleAsync(
            row => row.CareerProfileId == profile.Id
                && row.VersionNumber == profile.CurrentVersionNumber
                && row.Status == "published",
            Ct);
        return (profile, version);
    }

    private static async Task<(Guid InterviewId, Guid TurnId)> SeedSourceInterviewAsync(
        AppDbContext db,
        string profileKey,
        string competencyKey,
        DateTimeOffset at)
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
        return (interviewId, turnId);
    }

    private static async Task SeedDrillAsync(
        AppDbContext db,
        CareerProfile profile,
        CareerProfileVersion version,
        Guid interviewId,
        Guid turnId,
        string question,
        string competencyKey,
        DateTimeOffset at,
        string evaluationJson)
    {
        db.PracticeDrills.Add(new PracticeDrill
        {
            Id = Guid.NewGuid(),
            SourceInterviewId = interviewId,
            SourceTurnId = turnId,
            CareerProfileId = profile.Id,
            CareerProfileVersionId = version.Id,
            Question = question,
            CompetencyKey = competencyKey,
            QuestionType = "concept",
            TargetLevel = InterviewTargetLevels.Mid,
            JudgedLevel = InterviewTargetLevels.Mid,
            Status = PracticeDrillStatuses.Evaluated,
            AnswerId = Guid.NewGuid(),
            Answer = "Answer.",
            AnsweredAt = at,
            Evaluation = evaluationJson,
            ModelId = "test-reasoning",
            PromptVersion = "answer-eval-5",
            EvaluatedAt = at,
            CreatedAt = at,
            UpdatedAt = at,
        });
        await db.SaveChangesAsync(Ct);
    }

    private static string EvaluationJson(int score) =>
        $$"""{"dimensions":[{"key":"technical_accuracy","displayName":"Technical Accuracy","score":{{score}},"assessed":true,"evidence":"Evidence."}],"strengths":[],"weaknesses":[],"improvedAnswer":""}""";

    private static async Task<JsonElement> GetPlanAsync(HttpClient client, string profileKey)
    {
        var response = await client.GetAsync(
            $"/api/v1/learning-plan?careerProfileKey={Uri.EscapeDataString(profileKey)}",
            Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static async Task<JsonElement> PostPlanAsync(
        HttpClient client,
        string token,
        string path)
    {
        var response = await ApiClient.SendAsync(client, HttpMethod.Post, path, token, null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static async Task AssertValidationAsync(
        HttpResponseMessage response,
        string field,
        string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal(
            message,
            body.GetProperty("errors").GetProperty(field).EnumerateArray().First().GetString());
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
