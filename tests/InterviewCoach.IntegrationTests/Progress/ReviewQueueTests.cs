using System.Net;
using System.Text;
using System.Text.Json;
using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Domain.Coding;
using InterviewCoach.Domain.Drills;
using InterviewCoach.Domain.Glossary;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.PrepBank;
using InterviewCoach.Domain.Progress;
using InterviewCoach.Domain.Study;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Drills;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.Progress;

[Collection("api-progress")]
public sealed class ReviewQueueTests(ApiFactory factory) : IAsyncLifetime
{
    private const string Dotnet = "dotnet-backend-engineer";
    private const string DotnetDisplay = ".NET Backend Engineer";
    private const string Ai = "ai-engineer";
    private const string AiDisplay = "AI Engineer";

    private const string DefaultQuizJson = """
        [{"id":"q1","prompt":"Prompt one","options":["A","B"],"correctOptionIndex":0,"explanation":"Explanation one"},{"id":"q2","prompt":"Prompt two","options":["A","B"],"correctOptionIndex":0,"explanation":"Explanation two"},{"id":"q3","prompt":"Prompt three","options":["A","B"],"correctOptionIndex":0,"explanation":"Explanation three"},{"id":"q4","prompt":"Prompt four","options":["A","B"],"correctOptionIndex":0,"explanation":"Explanation four"}]
        """;

    private const string ExplainBackJson = """
        [{"id":"e1","prompt":"Explain caching","keyPoints":["Stores results","Cuts latency","Needs invalidation"],"modelAnswer":"Caching keeps results.","citations":[]},{"id":"e2","prompt":"Explain queues","keyPoints":["Buffers work","Decouples services"],"modelAnswer":"Queues buffer work.","citations":[]}]
        """;

    private static readonly DateTimeOffset Base = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM review_completions;", Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM coding_attempts;", Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM practice_drills;", Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM prep_bank_progress;", Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM glossary_term_progress;", Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM study_explain_back_attempts;", Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM review_completions;", Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM coding_attempts;", Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM practice_drills;", Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM prep_bank_progress;", Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM glossary_term_progress;", Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM study_explain_back_attempts;", Ct);
    }

    [Fact]
    public async Task Empty_queue_shape_and_manila_today_boundary()
    {
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 21, 15, 59, 59, TimeSpan.Zero));
        using var host = HostWithClock(clock);
        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("review-empty"));

        var empty = await GetReviewAsync(client);
        Assert.Equal("2026-12-21", empty.GetProperty("today").GetString());
        Assert.Equal(0, empty.GetProperty("totalCount").GetInt32());
        var counts = empty.GetProperty("counts");
        Assert.Equal(0, counts.GetProperty("learningPlan").GetInt32());
        Assert.Equal(0, counts.GetProperty("quizMiss").GetInt32());
        Assert.Equal(0, counts.GetProperty("drill").GetInt32());
        Assert.Equal(0, counts.GetProperty("prepBank").GetInt32());
        Assert.Equal(0, counts.GetProperty("total").GetInt32());
        Assert.Equal(JsonValueKind.Null, empty.GetProperty("nextReviewAt").ValueKind);
        Assert.Empty(empty.GetProperty("items").EnumerateArray());

        clock.Now = new DateTimeOffset(2026, 12, 21, 16, 0, 0, TimeSpan.Zero);
        var afterManilaMidnight = await GetReviewAsync(client);
        Assert.Equal("2026-12-22", afterManilaMidnight.GetProperty("today").GetString());
        Assert.Equal(0, afterManilaMidnight.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Key_free_no_consent_user_can_read_and_complete_a_review_item()
    {
        using var host = factory.WithConfig();
        var email = UniqueEmail("review-noconsent");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        await SeedDrillRowAsync(
            userId, Ai, "ai-rag-retrieval-quality", "ai.retrieval-search", InterviewDrillRatings.NeedsPractice, DateTimeOffset.UtcNow.AddHours(-1));

        var consent = await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/settings/consent", token, null);
        Assert.Equal(HttpStatusCode.NoContent, consent.StatusCode);

        var queue = await GetReviewAsync(client);
        Assert.Equal(1, queue.GetProperty("totalCount").GetInt32());
        var item = Assert.Single(queue.GetProperty("items").EnumerateArray());
        Assert.Equal("drill", item.GetProperty("source").GetString());

        var completed = await CompleteAsync(client, token, "drill", "ai-engineer:ai-rag-retrieval-quality");
        Assert.Equal("drill", completed.GetProperty("source").GetString());
        Assert.Equal("ai-engineer:ai-rag-retrieval-quality", completed.GetProperty("itemKey").GetString());
    }

    [Fact]
    public async Task Learning_plan_item_due_completion_idempotency_progress_and_boundary()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-plan");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var planItemId = await SeedPlanItemAsync(userId, Dotnet, "dotnet.async-concurrency");
        await SeedInterviewEvidenceAsync(userId, Dotnet, "dotnet.async-concurrency", 8, Base.AddDays(-2));
        var canonicalKey = planItemId.ToString("D").ToLowerInvariant();

        var queue = await GetReviewAsync(client);
        Assert.Equal("2026-12-21", queue.GetProperty("today").GetString());
        Assert.Equal(1, queue.GetProperty("totalCount").GetInt32());
        var counts = queue.GetProperty("counts");
        Assert.Equal(1, counts.GetProperty("learningPlan").GetInt32());
        Assert.Equal(0, counts.GetProperty("quizMiss").GetInt32());
        Assert.Equal(0, counts.GetProperty("drill").GetInt32());
        Assert.Equal(1, counts.GetProperty("total").GetInt32());
        Assert.Equal(JsonValueKind.Null, queue.GetProperty("nextReviewAt").ValueKind);
        var item = Assert.Single(queue.GetProperty("items").EnumerateArray());
        Assert.Equal("learning_plan", item.GetProperty("source").GetString());
        Assert.Equal(canonicalKey, item.GetProperty("itemKey").GetString());
        Assert.Equal(Dotnet, item.GetProperty("profileKey").GetString());
        Assert.Equal(DotnetDisplay, item.GetProperty("profileDisplayName").GetString());
        Assert.Equal("dotnet.async-concurrency", item.GetProperty("competencyKey").GetString());
        Assert.Equal("Async and concurrency", item.GetProperty("competencyDisplayName").GetString());
        Assert.Equal("Async and concurrency", item.GetProperty("title").GetString());
        Assert.Equal("Review due — practice this competency again.", item.GetProperty("description").GetString());
        Assert.Equal(Base.AddDays(-1), item.GetProperty("dueAt").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("drillId").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("studyWorkspaceId").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("studyLessonId").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("quizQuestionId").ValueKind);

        var progress = await GetPlanItemAsync(client, Dotnet, planItemId);
        Assert.Equal(Base.AddDays(-1), progress.GetProperty("nextReviewAt").GetDateTimeOffset());
        Assert.True(progress.GetProperty("reviewDue").GetBoolean());
        Assert.Equal("developing", progress.GetProperty("mastery").GetString());
        Assert.Equal(80, progress.GetProperty("masteryScore").GetInt32());
        Assert.Equal(1, progress.GetProperty("evidenceCount").GetInt32());

        var completed = await CompleteAsync(client, token, "learning_plan", canonicalKey.ToUpperInvariant());
        Assert.Equal("learning_plan", completed.GetProperty("source").GetString());
        Assert.Equal(canonicalKey, completed.GetProperty("itemKey").GetString());
        Assert.Equal(Base, completed.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddDays(1), completed.GetProperty("nextReviewAt").GetDateTimeOffset());
        var completionId = Guid.Empty;
        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.ReviewCompletions.SingleAsync(Ct);
            completionId = row.Id;
            Assert.Equal("learning_plan", row.Source);
            Assert.Equal(canonicalKey, row.ItemKey);
            Assert.Equal(Base, row.CompletedAt);
            Assert.Equal(Base.AddDays(1), row.NextReviewAt);
            return true;
        });

        var suppressed = await GetReviewAsync(client);
        Assert.Equal(0, suppressed.GetProperty("totalCount").GetInt32());
        Assert.Empty(suppressed.GetProperty("items").EnumerateArray());
        Assert.Equal(Base.AddDays(1), suppressed.GetProperty("nextReviewAt").GetDateTimeOffset());

        var progressAfter = await GetPlanItemAsync(client, Dotnet, planItemId);
        Assert.Equal(Base.AddDays(1), progressAfter.GetProperty("nextReviewAt").GetDateTimeOffset());
        Assert.False(progressAfter.GetProperty("reviewDue").GetBoolean());
        Assert.Equal("developing", progressAfter.GetProperty("mastery").GetString());
        Assert.Equal(80, progressAfter.GetProperty("masteryScore").GetInt32());
        Assert.Equal(1, progressAfter.GetProperty("evidenceCount").GetInt32());

        var replay = await CompleteAsync(client, token, "learning_plan", canonicalKey);
        Assert.Equal(Base, replay.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddDays(1), replay.GetProperty("nextReviewAt").GetDateTimeOffset());

        clock.Now = Base.AddDays(1).AddTicks(-1);
        Assert.Equal(0, (await GetReviewAsync(client)).GetProperty("totalCount").GetInt32());
        var stillActive = await CompleteAsync(client, token, "learning_plan", canonicalKey);
        Assert.Equal(Base, stillActive.GetProperty("completedAt").GetDateTimeOffset());
        Assert.False((await GetPlanItemAsync(client, Dotnet, planItemId)).GetProperty("reviewDue").GetBoolean());

        clock.Now = Base.AddDays(1);
        var dueAtBoundary = await GetReviewAsync(client);
        Assert.Equal(1, dueAtBoundary.GetProperty("totalCount").GetInt32());
        Assert.Equal(JsonValueKind.Null, dueAtBoundary.GetProperty("nextReviewAt").ValueKind);
        var boundaryItem = Assert.Single(dueAtBoundary.GetProperty("items").EnumerateArray());
        Assert.Equal(Base.AddDays(1), boundaryItem.GetProperty("dueAt").GetDateTimeOffset());
        Assert.True((await GetPlanItemAsync(client, Dotnet, planItemId)).GetProperty("reviewDue").GetBoolean());

        var rescheduled = await CompleteAsync(client, token, "learning_plan", canonicalKey);
        Assert.Equal(Base.AddDays(1), rescheduled.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddDays(2), rescheduled.GetProperty("nextReviewAt").GetDateTimeOffset());
        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.ReviewCompletions.SingleAsync(Ct);
            Assert.Equal(completionId, row.Id);
            Assert.Equal(Base.AddDays(1), row.CompletedAt);
            Assert.Equal(Base.AddDays(2), row.NextReviewAt);
            Assert.Equal(0, await db.SkillAssessments.CountAsync(Ct));
            return true;
        });
    }

    [Theory]
    [InlineData(new[] { 6, 6 }, 2, "developing", 60)]
    [InlineData(new[] { 7, 7 }, 7, "proficient", 70)]
    public async Task Learning_plan_completion_uses_two_or_seven_day_interval(
        int[] evaluationScores,
        int expectedDays,
        string expectedMastery,
        int expectedScore)
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-plan-interval");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var planItemId = await SeedPlanItemAsync(userId, Dotnet, "dotnet.async-concurrency");
        for (var index = 0; index < evaluationScores.Length; index++)
        {
            await SeedInterviewEvidenceAsync(
                userId,
                Dotnet,
                "dotnet.async-concurrency",
                evaluationScores[index],
                Base.AddDays(-10 - index));
        }

        var queue = await GetReviewAsync(client);
        var item = Assert.Single(queue.GetProperty("items").EnumerateArray());
        Assert.Equal("learning_plan", item.GetProperty("source").GetString());

        var completed = await CompleteAsync(client, token, "learning_plan", planItemId.ToString("D"));
        Assert.Equal(Base, completed.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddDays(expectedDays), completed.GetProperty("nextReviewAt").GetDateTimeOffset());
        var progress = await GetPlanItemAsync(client, Dotnet, planItemId);
        Assert.Equal(expectedMastery, progress.GetProperty("mastery").GetString());
        Assert.Equal(expectedScore, progress.GetProperty("masteryScore").GetInt32());
        Assert.False(progress.GetProperty("reviewDue").GetBoolean());
    }

    [Fact]
    public async Task Learning_plan_items_order_hide_future_not_started_and_stale_and_report_next_review()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-plan-order");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);

        await SeedPlanItemAsync(userId, Dotnet, "dotnet.async-concurrency");
        await SeedInterviewEvidenceAsync(userId, Dotnet, "dotnet.async-concurrency", 8, Base.AddDays(-5));
        await SeedPlanItemAsync(userId, Dotnet, "dotnet.performance-reliability");
        await SeedInterviewEvidenceAsync(userId, Dotnet, "dotnet.performance-reliability", 8, Base.AddDays(-2));
        await SeedPlanItemAsync(userId, Dotnet, "dotnet.csharp-type-system");
        await SeedInterviewEvidenceAsync(userId, Dotnet, "dotnet.csharp-type-system", 8, Base.AddDays(-2));
        await SeedPlanItemAsync(userId, Ai, "ai.retrieval-search");
        await SeedInterviewEvidenceAsync(userId, Ai, "ai.retrieval-search", 8, Base.AddDays(-2));
        await SeedPlanItemAsync(userId, Dotnet, "dotnet.memory-gc");
        await SeedInterviewEvidenceAsync(userId, Dotnet, "dotnet.memory-gc", 8, Base);
        await SeedPlanItemAsync(userId, Dotnet, "dotnet.authn-authz");
        await SeedPlanItemAsync(userId, Dotnet, "dotnet.removed-key");

        var queue = await GetReviewAsync(client);
        Assert.Equal(4, queue.GetProperty("totalCount").GetInt32());
        Assert.Equal(4, queue.GetProperty("counts").GetProperty("learningPlan").GetInt32());
        Assert.Equal(Base.AddDays(1), queue.GetProperty("nextReviewAt").GetDateTimeOffset());
        var keys = queue.GetProperty("items").EnumerateArray()
            .Select(item => $"{item.GetProperty("profileKey").GetString()}|{item.GetProperty("competencyKey").GetString()}")
            .ToList();
        Assert.Equal(
            [
                "dotnet-backend-engineer|dotnet.async-concurrency",
                "ai-engineer|ai.retrieval-search",
                "dotnet-backend-engineer|dotnet.csharp-type-system",
                "dotnet-backend-engineer|dotnet.performance-reliability",
            ],
            keys);
    }

    [Fact]
    public async Task Evidence_deletion_shortens_learning_plan_interval_and_reschedules_stale_completion()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-plan-shortening");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var planItemId = await SeedPlanItemAsync(userId, Dotnet, "dotnet.async-concurrency");
        var canonicalKey = planItemId.ToString("D");
        var firstInterviewId = await SeedInterviewEvidenceAsync(userId, Dotnet, "dotnet.async-concurrency", 7, Base.AddDays(-10));
        await SeedInterviewEvidenceAsync(userId, Dotnet, "dotnet.async-concurrency", 7, Base.AddDays(-10).AddHours(1));

        var initial = await GetReviewAsync(client);
        Assert.Equal(1, initial.GetProperty("totalCount").GetInt32());
        var completed = await CompleteAsync(client, token, "learning_plan", canonicalKey);
        Assert.Equal(Base.AddDays(7), completed.GetProperty("nextReviewAt").GetDateTimeOffset());

        await ExecuteUserDbAsync(userId, async db =>
        {
            await db.Interviews.Where(interview => interview.Id == firstInterviewId).ExecuteDeleteAsync(Ct);
        });
        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.ReviewCompletions.SingleAsync(Ct);
            Assert.Equal(Base.AddDays(7), row.NextReviewAt);
            return true;
        });

        clock.Now = Base.AddDays(2);
        var recomputedDue = await GetReviewAsync(client);
        Assert.Equal(1, recomputedDue.GetProperty("totalCount").GetInt32());
        var item = Assert.Single(recomputedDue.GetProperty("items").EnumerateArray());
        Assert.Equal("learning_plan", item.GetProperty("source").GetString());
        Assert.Equal(Base.AddDays(1), item.GetProperty("dueAt").GetDateTimeOffset());
        var progress = await GetPlanItemAsync(client, Dotnet, planItemId);
        Assert.Equal(Base.AddDays(1), progress.GetProperty("nextReviewAt").GetDateTimeOffset());
        Assert.True(progress.GetProperty("reviewDue").GetBoolean());
        Assert.Equal(1, progress.GetProperty("evidenceCount").GetInt32());

        var rescheduled = await CompleteAsync(client, token, "learning_plan", canonicalKey);
        Assert.Equal(Base.AddDays(2), rescheduled.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddDays(3), rescheduled.GetProperty("nextReviewAt").GetDateTimeOffset());
        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.ReviewCompletions.SingleAsync(Ct);
            Assert.Equal(Base.AddDays(2), row.CompletedAt);
            Assert.Equal(Base.AddDays(3), row.NextReviewAt);
            return true;
        });
    }

    [Fact]
    public async Task Orphan_learning_plan_completion_after_item_completion_is_ignored_and_not_found()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-plan-orphan");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var planItemId = await SeedPlanItemAsync(userId, Dotnet, "dotnet.async-concurrency");
        await SeedInterviewEvidenceAsync(userId, Dotnet, "dotnet.async-concurrency", 8, Base.AddDays(-2));
        var canonicalKey = planItemId.ToString("D");
        await CompleteAsync(client, token, "learning_plan", canonicalKey);

        var completed = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/learning-plan/items/{planItemId}/complete?careerProfileKey={Dotnet}",
            token,
            null);
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);

        var queue = await GetReviewAsync(client);
        Assert.Equal(0, queue.GetProperty("totalCount").GetInt32());
        await AssertReviewNotFoundAsync(
            await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                "/api/v1/review/complete",
                token,
                new { source = "learning_plan", itemKey = canonicalKey }));
        await WithUserDbAsync(userId, async db =>
        {
            Assert.Equal(1, await db.ReviewCompletions.CountAsync(Ct));
            return true;
        });
    }

    [Fact]
    public async Task Quiz_misses_come_from_latest_attempt_only_and_omit_answers()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-quiz");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var (workspaceId, lessonId) = await SeedWorkspaceAndLessonAsync(
            userId, Dotnet, "dotnet.async-concurrency", "Lesson A");
        await SeedAttemptAsync(userId, lessonId, Base.AddHours(-2), AnswersJson("q3"));
        await SeedAttemptAsync(userId, lessonId, Base.AddHours(-1), AnswersJson("q1", "q2"));

        var queue = await GetReviewAsync(client);
        Assert.Equal(2, queue.GetProperty("totalCount").GetInt32());
        var counts = queue.GetProperty("counts");
        Assert.Equal(0, counts.GetProperty("learningPlan").GetInt32());
        Assert.Equal(2, counts.GetProperty("quizMiss").GetInt32());
        Assert.Equal(0, counts.GetProperty("drill").GetInt32());
        Assert.Equal(2, counts.GetProperty("total").GetInt32());
        Assert.Equal(JsonValueKind.Null, queue.GetProperty("nextReviewAt").ValueKind);
        var items = queue.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(["q1", "q2"], items.Select(item => item.GetProperty("quizQuestionId").GetString()).ToList());
        var expectedKeys = new[]
        {
            $"{lessonId:D}:q1",
            $"{lessonId:D}:q2",
        };
        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            Assert.Equal("quiz_miss", item.GetProperty("source").GetString());
            Assert.Equal(expectedKeys[index], item.GetProperty("itemKey").GetString());
            Assert.Equal(Dotnet, item.GetProperty("profileKey").GetString());
            Assert.Equal(DotnetDisplay, item.GetProperty("profileDisplayName").GetString());
            Assert.Equal("dotnet.async-concurrency", item.GetProperty("competencyKey").GetString());
            Assert.Equal("Async and concurrency", item.GetProperty("competencyDisplayName").GetString());
            Assert.Equal("Lesson A", item.GetProperty("title").GetString());
            Assert.Equal("Missed in the latest quiz attempt.", item.GetProperty("description").GetString());
            Assert.Equal(Base.AddHours(-1), item.GetProperty("dueAt").GetDateTimeOffset());
            Assert.Equal(JsonValueKind.Null, item.GetProperty("drillId").ValueKind);
            Assert.Equal(workspaceId, item.GetProperty("studyWorkspaceId").GetGuid());
            Assert.Equal(lessonId, item.GetProperty("studyLessonId").GetGuid());
            var content = item.GetProperty("quizQuestion");
            Assert.Equal(
                ["options", "prompt"],
                content.EnumerateObject()
                    .Select(property => property.Name)
                    .Order(StringComparer.Ordinal)
                    .ToList());
            Assert.Equal(index == 0 ? "Prompt one" : "Prompt two", content.GetProperty("prompt").GetString());
            Assert.Equal(
                ["A", "B"],
                content.GetProperty("options").EnumerateArray().Select(option => option.GetString()).ToList());
            Assert.Equal(JsonValueKind.Null, item.GetProperty("prepBankContent").ValueKind);
        }

        var raw = await (await client.GetAsync("/api/v1/review", Ct)).Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain("Explanation one", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("correct", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("explanation", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(email, raw, StringComparison.Ordinal);
        foreach (var forbidden in new[]
                 {
                     "\"correctOptionIndex\"",
                     "\"explanation\"",
                     "\"selectedOptionIndex\"",
                     "\"results\"",
                     "\"answers\"",
                 })
        {
            Assert.DoesNotContain(forbidden, raw, StringComparison.Ordinal);
        }

        foreach (var key in expectedKeys)
        {
            var completed = await CompleteAsync(client, token, "quiz_miss", key);
            Assert.Equal("quiz_miss", completed.GetProperty("source").GetString());
            Assert.Equal(key, completed.GetProperty("itemKey").GetString());
            Assert.Equal(Base, completed.GetProperty("completedAt").GetDateTimeOffset());
            Assert.Equal(Base.AddDays(2), completed.GetProperty("nextReviewAt").GetDateTimeOffset());
        }

        var suppressed = await GetReviewAsync(client);
        Assert.Equal(0, suppressed.GetProperty("totalCount").GetInt32());

        clock.Now = Base.AddMinutes(5);
        var replay = await CompleteAsync(client, token, "quiz_miss", expectedKeys[0]);
        Assert.Equal(Base, replay.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddDays(2), replay.GetProperty("nextReviewAt").GetDateTimeOffset());

        clock.Now = Base.AddHours(1);
        await SeedAttemptAsync(userId, lessonId, Base.AddHours(1), AnswersJson("q1"));
        var reMissed = await GetReviewAsync(client);
        Assert.Equal(1, reMissed.GetProperty("totalCount").GetInt32());
        var reMissedItem = Assert.Single(reMissed.GetProperty("items").EnumerateArray());
        Assert.Equal("q1", reMissedItem.GetProperty("quizQuestionId").GetString());
        Assert.Equal(Base.AddHours(1), reMissedItem.GetProperty("dueAt").GetDateTimeOffset());

        var recompleted = await CompleteAsync(client, token, "quiz_miss", expectedKeys[0]);
        Assert.Equal(Base.AddHours(1), recompleted.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddHours(1).AddDays(2), recompleted.GetProperty("nextReviewAt").GetDateTimeOffset());

        clock.Now = Base.AddHours(2);
        await SeedAttemptAsync(userId, lessonId, Base.AddHours(2), AnswersJson());
        var clean = await GetReviewAsync(client);
        Assert.Equal(0, clean.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Review_queue_content_is_read_only_and_scoped_to_item_source()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-content-scope");
        var otherEmail = UniqueEmail("review-content-other");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var (otherClient, _) = await ApiClient.SignedInAsync(host, email: otherEmail);
        var userId = await UserIdAsync(email);

        await SeedPlanItemAsync(userId, Dotnet, "dotnet.async-concurrency");
        await SeedInterviewEvidenceAsync(userId, Dotnet, "dotnet.async-concurrency", 8, Base.AddDays(-5));
        var (_, lessonId) = await SeedWorkspaceAndLessonAsync(userId, Dotnet, "dotnet.async-concurrency", "Lesson A");
        await SeedAttemptAsync(userId, lessonId, Base.AddHours(-1), AnswersJson("q1"));
        await SeedDrillRowAsync(userId, Ai, "ai-rag-retrieval-quality", "ai.retrieval-search", InterviewDrillRatings.NeedsPractice, Base.AddHours(-2));
        const string prepKey = "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1";
        await SeedPrepBankRowAsync(userId, Dotnet, prepKey, "dotnet.csharp-type-system", PrepBankRatings.NeedsPractice, Base.AddHours(-3));
        var expectedPrep = await PrepBankItemAsync(client, Dotnet, prepKey);

        var before = await SnapshotRecallAsync(userId);
        var queue = await GetReviewAsync(client);
        var after = await SnapshotRecallAsync(userId);

        Assert.Equal(4, queue.GetProperty("totalCount").GetInt32());
        Assert.Equal(before, after);
        var items = queue.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(4, items.Count);

        var quiz = items.Single(item => item.GetProperty("source").GetString() == "quiz_miss");
        Assert.Equal(JsonValueKind.Object, quiz.GetProperty("quizQuestion").ValueKind);
        Assert.Equal(JsonValueKind.Null, quiz.GetProperty("prepBankContent").ValueKind);

        var prep = items.Single(item => item.GetProperty("source").GetString() == "prep_bank");
        Assert.Equal(JsonValueKind.Null, prep.GetProperty("quizQuestion").ValueKind);
        var content = prep.GetProperty("prepBankContent");
        Assert.Equal(
            ["modelAnswer", "rubricSignal", "source"],
            content.EnumerateObject()
                .Select(property => property.Name)
                .Order(StringComparer.Ordinal)
                .ToList());
        Assert.Equal(expectedPrep.ModelAnswer, content.GetProperty("modelAnswer").GetString());
        Assert.Equal(expectedPrep.RubricSignal, content.GetProperty("rubricSignal").GetString());
        var source = content.GetProperty("source");
        Assert.Equal(
            ["publisher", "title", "url"],
            source.EnumerateObject()
                .Select(property => property.Name)
                .Order(StringComparer.Ordinal)
                .ToList());
        Assert.Equal(expectedPrep.Source.Title, source.GetProperty("title").GetString());
        Assert.Equal(expectedPrep.Source.Publisher, source.GetProperty("publisher").GetString());
        Assert.Equal(expectedPrep.Source.Url, source.GetProperty("url").GetString());

        foreach (var sourceName in new[] { "learning_plan", "drill" })
        {
            var item = items.Single(row => row.GetProperty("source").GetString() == sourceName);
            Assert.Equal(JsonValueKind.Null, item.GetProperty("quizQuestion").ValueKind);
            Assert.Equal(JsonValueKind.Null, item.GetProperty("prepBankContent").ValueKind);
        }

        Assert.Equal(0, (await GetReviewAsync(otherClient)).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Quiz_misses_filter_legacy_corrupt_and_absent_ids_and_corrupt_answers()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-quiz-filter");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var (_, filteredLessonId) = await SeedWorkspaceAndLessonAsync(userId, Dotnet, "dotnet.async-concurrency", "Filtered");
        await SeedAttemptAsync(
            userId,
            filteredLessonId,
            Base.AddHours(-1),
            AnswersJson("question-1", "q0", "Q1", "q5", "q1"),
            totalCount: 9,
            correctCount: 3);
        var (_, corruptLessonId) = await SeedWorkspaceAndLessonAsync(userId, Dotnet, "dotnet.async-concurrency", "Corrupt");
        await SeedAttemptAsync(userId, corruptLessonId, Base.AddHours(-1), "{}");

        var queue = await GetReviewAsync(client);
        Assert.Equal(1, queue.GetProperty("totalCount").GetInt32());
        var item = Assert.Single(queue.GetProperty("items").EnumerateArray());
        Assert.Equal($"{filteredLessonId:D}:q1", item.GetProperty("itemKey").GetString());
        Assert.Equal("q1", item.GetProperty("quizQuestionId").GetString());
        Assert.Equal("Filtered", item.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Quiz_miss_display_fallbacks_follow_study_link_resolution()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-quiz-display");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var (staleWorkspaceId, staleLessonId) = await SeedWorkspaceAndLessonAsync(
            userId, Dotnet, "dotnet.removed-key", "Stale competency");
        await SeedAttemptAsync(userId, staleLessonId, Base.AddHours(-3), AnswersJson("q1"));
        var (topicWorkspaceId, topicLessonId) = await SeedWorkspaceAndLessonAsync(
            userId, null, "dotnet.async-concurrency", "Topic only");
        await SeedAttemptAsync(userId, topicLessonId, Base.AddHours(-2), AnswersJson("q1"));
        var (missingWorkspaceId, missingLessonId) = await SeedWorkspaceAndLessonAsync(
            userId, "missing-profile", "dotnet.async-concurrency", "Missing profile");
        await SeedAttemptAsync(userId, missingLessonId, Base.AddHours(-1), AnswersJson("q1"));

        var queue = await GetReviewAsync(client);
        Assert.Equal(3, queue.GetProperty("totalCount").GetInt32());
        var items = queue.GetProperty("items").EnumerateArray()
            .ToDictionary(item => item.GetProperty("studyWorkspaceId").GetGuid(), item => item.Clone());

        var stale = items[staleWorkspaceId];
        Assert.Equal(Dotnet, stale.GetProperty("profileKey").GetString());
        Assert.Equal(DotnetDisplay, stale.GetProperty("profileDisplayName").GetString());
        Assert.Equal("dotnet.removed-key", stale.GetProperty("competencyKey").GetString());
        Assert.Equal(JsonValueKind.Null, stale.GetProperty("competencyDisplayName").ValueKind);

        var topic = items[topicWorkspaceId];
        Assert.Equal(JsonValueKind.Null, topic.GetProperty("profileKey").ValueKind);
        Assert.Equal(JsonValueKind.Null, topic.GetProperty("profileDisplayName").ValueKind);
        Assert.Equal(JsonValueKind.Null, topic.GetProperty("competencyKey").ValueKind);
        Assert.Equal(JsonValueKind.Null, topic.GetProperty("competencyDisplayName").ValueKind);

        var missing = items[missingWorkspaceId];
        Assert.Equal(JsonValueKind.Null, missing.GetProperty("profileKey").ValueKind);
        Assert.Equal(JsonValueKind.Null, missing.GetProperty("profileDisplayName").ValueKind);
        Assert.Equal(JsonValueKind.Null, missing.GetProperty("competencyKey").ValueKind);
        Assert.Equal(JsonValueKind.Null, missing.GetProperty("competencyDisplayName").ValueKind);
    }

    [Fact]
    public async Task Quiz_miss_completion_suppresses_re_dues_and_respects_isolation_and_cascade_delete()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var emailA = UniqueEmail("review-quiz-a");
        var emailB = UniqueEmail("review-quiz-b");
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: emailB);
        var userIdA = await UserIdAsync(emailA);
        var (workspaceId, lessonId) = await SeedWorkspaceAndLessonAsync(userIdA, Dotnet, "dotnet.async-concurrency", "Lesson A");
        await SeedAttemptAsync(userIdA, lessonId, Base.AddHours(-1), AnswersJson("q1"));
        var key = $"{lessonId:D}:q1";

        Assert.Equal(0, (await GetReviewAsync(clientB)).GetProperty("totalCount").GetInt32());
        await AssertReviewNotFoundAsync(
            await ApiClient.SendAsync(
                clientB,
                HttpMethod.Post,
                "/api/v1/review/complete",
                tokenB,
                new { source = "quiz_miss", itemKey = key }));

        var completed = await CompleteAsync(clientA, tokenA, "quiz_miss", key);
        Assert.Equal(Base.AddDays(2), completed.GetProperty("nextReviewAt").GetDateTimeOffset());
        Assert.Equal(0, (await GetReviewAsync(clientA)).GetProperty("totalCount").GetInt32());

        await ExecuteUserDbAsync(userIdA, async db =>
        {
            await db.StudyWorkspaces.Where(workspace => workspace.Id == workspaceId).ExecuteDeleteAsync(Ct);
        });
        Assert.Equal(0, (await GetReviewAsync(clientA)).GetProperty("totalCount").GetInt32());
        await AssertReviewNotFoundAsync(
            await ApiClient.SendAsync(
                clientA,
                HttpMethod.Post,
                "/api/v1/review/complete",
                tokenA,
                new { source = "quiz_miss", itemKey = key }));
        await WithUserDbAsync(userIdA, async db =>
        {
            Assert.Equal(1, await db.ReviewCompletions.CountAsync(Ct));
            Assert.Equal(0, await db.StudyLessons.CountAsync(Ct));
            return true;
        });
    }

    [Fact]
    public async Task Drill_items_use_catalog_and_completion_redue_clear_and_profile_reset()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-drill");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        await SeedDrillRowAsync(userId, Ai, "ai-rag-retrieval-quality", "ai.retrieval-search", InterviewDrillRatings.NeedsPractice, Base.AddHours(-2));
        await SeedDrillRowAsync(userId, Ai, "ai-eval-release-decision", "ai.offline-online-evaluation", InterviewDrillRatings.Solid, Base.AddHours(-1));
        await SeedDrillRowAsync(userId, Dotnet, "dotnet-async-threadpool", "dotnet.async-concurrency", InterviewDrillRatings.Strong, Base.AddHours(-1));
        await SeedDrillRowAsync(userId, Ai, "unknown-drill", "ai.retrieval-search", InterviewDrillRatings.NeedsPractice, Base.AddHours(-1));

        var queue = await GetReviewAsync(client);
        Assert.Equal(1, queue.GetProperty("totalCount").GetInt32());
        var counts = queue.GetProperty("counts");
        Assert.Equal(1, counts.GetProperty("drill").GetInt32());
        Assert.Equal(1, counts.GetProperty("total").GetInt32());
        var item = Assert.Single(queue.GetProperty("items").EnumerateArray());
        Assert.Equal("drill", item.GetProperty("source").GetString());
        Assert.Equal("ai-engineer:ai-rag-retrieval-quality", item.GetProperty("itemKey").GetString());
        Assert.Equal(Ai, item.GetProperty("profileKey").GetString());
        Assert.Equal(AiDisplay, item.GetProperty("profileDisplayName").GetString());
        Assert.Equal("ai.retrieval-search", item.GetProperty("competencyKey").GetString());
        Assert.Equal("Retrieval and search", item.GetProperty("competencyDisplayName").GetString());
        Assert.Equal("A confidently wrong RAG answer", item.GetProperty("title").GetString());
        Assert.Equal("Rated Needs practice.", item.GetProperty("description").GetString());
        Assert.Equal(Base.AddHours(-2), item.GetProperty("dueAt").GetDateTimeOffset());
        Assert.Equal("ai-rag-retrieval-quality", item.GetProperty("drillId").GetString());

        const string key = "ai-engineer:ai-rag-retrieval-quality";
        var completed = await CompleteAsync(client, token, "drill", key);
        Assert.Equal(Base, completed.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddDays(2), completed.GetProperty("nextReviewAt").GetDateTimeOffset());
        Assert.Equal(0, (await GetReviewAsync(client)).GetProperty("totalCount").GetInt32());

        clock.Now = Base.AddHours(1);
        var replay = await CompleteAsync(client, token, "drill", key);
        Assert.Equal(Base, replay.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddDays(2), replay.GetProperty("nextReviewAt").GetDateTimeOffset());

        var needsPractice = await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/interview-drill-progress/{Ai}/ai-rag-retrieval-quality",
            token,
            new { rating = "needs-practice" });
        Assert.Equal(HttpStatusCode.OK, needsPractice.StatusCode);
        var reDue = await GetReviewAsync(client);
        Assert.Equal(1, reDue.GetProperty("totalCount").GetInt32());
        var reDueItem = Assert.Single(reDue.GetProperty("items").EnumerateArray());
        Assert.Equal(Base.AddHours(1), reDueItem.GetProperty("dueAt").GetDateTimeOffset());

        var recompleted = await CompleteAsync(client, token, "drill", key);
        Assert.Equal(Base.AddHours(1), recompleted.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddHours(1).AddDays(2), recompleted.GetProperty("nextReviewAt").GetDateTimeOffset());

        clock.Now = Base.AddHours(2);
        var solid = await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/interview-drill-progress/{Ai}/ai-rag-retrieval-quality",
            token,
            new { rating = "solid" });
        Assert.Equal(HttpStatusCode.OK, solid.StatusCode);
        Assert.Equal(0, (await GetReviewAsync(client)).GetProperty("totalCount").GetInt32());

        var needsPracticeAgain = await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/interview-drill-progress/{Ai}/ai-rag-retrieval-quality",
            token,
            new { rating = "needs-practice" });
        Assert.Equal(HttpStatusCode.OK, needsPracticeAgain.StatusCode);
        Assert.Equal(1, (await GetReviewAsync(client)).GetProperty("totalCount").GetInt32());

        var reset = await ApiClient.SendAsync(client, HttpMethod.Delete, $"/api/v1/interview-drill-progress/{Ai}", token, null);
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.Equal(0, (await GetReviewAsync(client)).GetProperty("totalCount").GetInt32());
        await WithUserDbAsync(userId, async db =>
        {
            Assert.Equal(1, await db.ReviewCompletions.CountAsync(Ct));
            return true;
        });
    }

    [Fact]
    public async Task A_behavioral_practice_drill_item_shows_its_display_name()
    {
        using var host = HostWithClock(new MutableTimeProvider(Base));
        var email = UniqueEmail("review-behavioral");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var (interviewId, turnId, profileId, versionId) = await SeedEndedInterviewAsync(userId, Dotnet);
        await SeedPracticeDrillAsync(
            userId,
            interviewId,
            turnId,
            profileId,
            versionId,
            "Tell me about a conflict.",
            "behavioral.conflict",
            "evaluated",
            WeakDrillEvaluationJson((4, true)),
            Base.AddHours(-2));

        var item = Assert.Single((await GetReviewAsync(client)).GetProperty("items").EnumerateArray());

        Assert.Equal("practice_drill", item.GetProperty("source").GetString());
        Assert.Equal("Behavioral: conflict", item.GetProperty("competencyDisplayName").GetString());
    }

    [Fact]
    public async Task Drill_falls_back_to_stored_keys_when_profile_is_not_current_and_is_user_scoped()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var emailA = UniqueEmail("review-drill-fallback-a");
        var emailB = UniqueEmail("review-drill-fallback-b");
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: emailB);
        var userIdA = await UserIdAsync(emailA);

        await SetProfileLifecycleAsync("engineering-manager", "retired");
        try
        {
            await SeedDrillRowAsync(
                userIdA,
                "engineering-manager",
                "em-delivery-risk",
                "engineering.delivery-risk",
                InterviewDrillRatings.NeedsPractice,
                Base.AddHours(-2));

            var queue = await GetReviewAsync(clientA);
            Assert.Equal(1, queue.GetProperty("totalCount").GetInt32());
            var item = Assert.Single(queue.GetProperty("items").EnumerateArray());
            Assert.Equal("engineering-manager", item.GetProperty("profileKey").GetString());
            Assert.Equal("engineering-manager", item.GetProperty("profileDisplayName").GetString());
            Assert.Equal("engineering.delivery-risk", item.GetProperty("competencyKey").GetString());
            Assert.Equal("engineering.delivery-risk", item.GetProperty("competencyDisplayName").GetString());
            Assert.Equal("Two weeks from launch, the core feature slips", item.GetProperty("title").GetString());

            Assert.Equal(0, (await GetReviewAsync(clientB)).GetProperty("totalCount").GetInt32());
            await AssertReviewNotFoundAsync(
                await ApiClient.SendAsync(
                    clientB,
                    HttpMethod.Post,
                    "/api/v1/review/complete",
                    tokenB,
                    new { source = "drill", itemKey = "engineering-manager:em-delivery-risk" }));
            var completed = await CompleteAsync(clientA, tokenA, "drill", "engineering-manager:em-delivery-risk");
            Assert.Equal("drill", completed.GetProperty("source").GetString());
        }
        finally
        {
            await SetProfileLifecycleAsync("engineering-manager", "active");
        }
    }

    private async Task SetProfileLifecycleAsync(string profileKey, string status)
    {
        await using var db = factory.CreateDbContext();
        var profile = await db.CareerProfiles.SingleAsync(row => row.ProfileKey == profileKey, Ct);
        profile.LifecycleStatus = status;
        await db.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task Session_round_robin_caps_at_five_with_full_counts_and_is_stable()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-session");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);

        await SeedPlanItemAsync(userId, Dotnet, "dotnet.async-concurrency");
        await SeedInterviewEvidenceAsync(userId, Dotnet, "dotnet.async-concurrency", 8, Base.AddDays(-5));
        await SeedPlanItemAsync(userId, Dotnet, "dotnet.performance-reliability");
        await SeedInterviewEvidenceAsync(userId, Dotnet, "dotnet.performance-reliability", 8, Base.AddDays(-4));

        var (_, lessonId) = await SeedWorkspaceAndLessonAsync(userId, Dotnet, "dotnet.async-concurrency", "Lesson A");
        await SeedAttemptAsync(userId, lessonId, Base.AddHours(-1), AnswersJson("q1", "q2", "q3"));

        await SeedDrillRowAsync(userId, Ai, "ai-rag-retrieval-quality", "ai.retrieval-search", InterviewDrillRatings.NeedsPractice, Base.AddHours(-3));
        await SeedDrillRowAsync(userId, Ai, "ai-prompt-injection-support-agent", "ai.prompt-injection-privacy", InterviewDrillRatings.NeedsPractice, Base.AddHours(-2));
        await SeedDrillRowAsync(userId, Ai, "ai-eval-release-decision", "ai.offline-online-evaluation", InterviewDrillRatings.NeedsPractice, Base.AddHours(-1));

        var first = await GetReviewAsync(client);
        Assert.Equal("2026-12-21", first.GetProperty("today").GetString());
        Assert.Equal(8, first.GetProperty("totalCount").GetInt32());
        var counts = first.GetProperty("counts");
        Assert.Equal(2, counts.GetProperty("learningPlan").GetInt32());
        Assert.Equal(3, counts.GetProperty("quizMiss").GetInt32());
        Assert.Equal(3, counts.GetProperty("drill").GetInt32());
        Assert.Equal(8, counts.GetProperty("total").GetInt32());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("nextReviewAt").ValueKind);
        var items = first.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(5, items.Count);
        Assert.Equal(
            ["learning_plan", "quiz_miss", "drill", "learning_plan", "quiz_miss"],
            items.Select(item => item.GetProperty("source").GetString()).ToList());
        Assert.Equal("dotnet.async-concurrency", items[0].GetProperty("competencyKey").GetString());
        Assert.Equal("q1", items[1].GetProperty("quizQuestionId").GetString());
        Assert.Equal("ai-rag-retrieval-quality", items[2].GetProperty("drillId").GetString());
        Assert.Equal("dotnet.performance-reliability", items[3].GetProperty("competencyKey").GetString());
        Assert.Equal("q2", items[4].GetProperty("quizQuestionId").GetString());

        var second = await GetReviewAsync(client);
        Assert.Equal(first.GetRawText(), second.GetRawText());
    }

    [Fact]
    public async Task Prep_bank_round_robin_mixes_four_sources_and_counts_prep_bank()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-four");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);

        await SeedPlanItemAsync(userId, Dotnet, "dotnet.async-concurrency");
        await SeedInterviewEvidenceAsync(userId, Dotnet, "dotnet.async-concurrency", 8, Base.AddDays(-5));
        var (_, lessonId) = await SeedWorkspaceAndLessonAsync(userId, Dotnet, "dotnet.async-concurrency", "Lesson");
        await SeedAttemptAsync(userId, lessonId, Base.AddHours(-1), AnswersJson("q1"));
        await SeedDrillRowAsync(userId, Ai, "ai-rag-retrieval-quality", "ai.retrieval-search", InterviewDrillRatings.NeedsPractice, Base.AddHours(-3));
        const string firstKey = "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1";
        const string secondKey = "dotnet-backend-engineer:dotnet.csharp-type-system:mid:1";
        await SeedPrepBankRowAsync(userId, Dotnet, firstKey, "dotnet.csharp-type-system", PrepBankRatings.NeedsPractice, Base.AddHours(-3));
        await SeedPrepBankRowAsync(userId, Dotnet, secondKey, "dotnet.csharp-type-system", PrepBankRatings.NeedsPractice, Base.AddHours(-2));

        var queue = await GetReviewAsync(client);
        Assert.Equal(5, queue.GetProperty("totalCount").GetInt32());
        var counts = queue.GetProperty("counts");
        Assert.Equal(1, counts.GetProperty("learningPlan").GetInt32());
        Assert.Equal(1, counts.GetProperty("quizMiss").GetInt32());
        Assert.Equal(1, counts.GetProperty("drill").GetInt32());
        Assert.Equal(2, counts.GetProperty("prepBank").GetInt32());
        Assert.Equal(5, counts.GetProperty("total").GetInt32());
        var items = queue.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(5, items.Count);
        Assert.Equal(
            ["learning_plan", "quiz_miss", "drill", "prep_bank", "prep_bank"],
            items.Select(item => item.GetProperty("source").GetString()).ToList());
        Assert.Equal(firstKey, items[3].GetProperty("itemKey").GetString());
        Assert.Equal(secondKey, items[4].GetProperty("itemKey").GetString());
        Assert.Equal(queue.GetRawText(), (await GetReviewAsync(client)).GetRawText());
    }

    [Fact]
    public async Task Prep_bank_due_items_derive_only_from_needs_practice_and_resolve_current_bank()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-prep-due");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);

        const string dotnetJunior = "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1";
        const string dotnetSenior = "dotnet-backend-engineer:dotnet.csharp-type-system:senior:1";
        const string dotnetMid = "dotnet-backend-engineer:dotnet.csharp-type-system:mid:1";
        const string dotnetGc = "dotnet-backend-engineer:dotnet.memory-gc:junior:1";
        const string aiJunior = "ai-engineer:ai.llm-mechanics:junior:1";
        var expectedDotnet = await PrepBankItemAsync(client, Dotnet, dotnetJunior);
        var expectedSenior = await PrepBankItemAsync(client, Dotnet, dotnetSenior);
        var expectedAi = await PrepBankItemAsync(client, Ai, aiJunior);

        await SeedPrepBankRowAsync(userId, Dotnet, dotnetJunior, "dotnet.csharp-type-system", PrepBankRatings.NeedsPractice, Base.AddHours(-3), saved: true, draft: "private draft");
        await SeedPrepBankRowAsync(userId, Dotnet, dotnetSenior, "dotnet.csharp-type-system", PrepBankRatings.NeedsPractice, Base.AddHours(-2));
        await SeedPrepBankRowAsync(userId, Dotnet, dotnetMid, "dotnet.csharp-type-system", PrepBankRatings.NeedsPractice, Base.AddHours(-2));
        await SeedPrepBankRowAsync(userId, Dotnet, dotnetGc, "dotnet.memory-gc", PrepBankRatings.NeedsPractice, Base.AddHours(-2));
        await SeedPrepBankRowAsync(userId, Ai, aiJunior, "ai.llm-mechanics", PrepBankRatings.NeedsPractice, Base.AddHours(-2));
        await SeedPrepBankRowAsync(userId, Dotnet, "dotnet-backend-engineer:dotnet.csharp-type-system:mid:2", "dotnet.csharp-type-system", PrepBankRatings.NeedsPractice, Base.AddHours(-2));
        await SeedPrepBankRowAsync(userId, "missing-profile", "missing-profile:foo.bar:junior:1", "foo.bar", PrepBankRatings.NeedsPractice, Base.AddHours(-2));
        await SeedPrepBankRowAsync(userId, Dotnet, "dotnet-backend-engineer:dotnet.csharp-type-system:senior:2", "dotnet.csharp-type-system", PrepBankRatings.GotIt, Base.AddHours(-2));
        await SeedPrepBankRowAsync(userId, Dotnet, "dotnet-backend-engineer:dotnet.memory-gc:mid:1", "dotnet.memory-gc", null, null, saved: true, draft: "bookmark only");
        await SeedPrepBankCompletionAsync(userId, dotnetMid, Base.AddHours(-3), Base.AddHours(20));

        var queue = await GetReviewAsync(client);
        Assert.Equal(5, queue.GetProperty("totalCount").GetInt32());
        var counts = queue.GetProperty("counts");
        Assert.Equal(5, counts.GetProperty("prepBank").GetInt32());
        Assert.Equal(0, counts.GetProperty("drill").GetInt32());
        Assert.Equal(5, counts.GetProperty("total").GetInt32());
        var items = queue.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(
            [dotnetJunior, aiJunior, dotnetMid, dotnetSenior, dotnetGc],
            items.Select(item => item.GetProperty("itemKey").GetString()).ToList());

        var first = items[0];
        Assert.Equal("prep_bank", first.GetProperty("source").GetString());
        Assert.Equal(dotnetJunior, first.GetProperty("itemKey").GetString());
        Assert.Equal(Dotnet, first.GetProperty("profileKey").GetString());
        Assert.Equal(DotnetDisplay, first.GetProperty("profileDisplayName").GetString());
        Assert.Equal("dotnet.csharp-type-system", first.GetProperty("competencyKey").GetString());
        Assert.Equal(expectedDotnet.CompetencyDisplayName, first.GetProperty("competencyDisplayName").GetString());
        Assert.Equal(expectedDotnet.Question, first.GetProperty("title").GetString());
        Assert.Equal("Rated Needs practice.", first.GetProperty("description").GetString());
        Assert.Equal(Base.AddHours(-3), first.GetProperty("dueAt").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("drillId").ValueKind);
        Assert.Equal(JsonValueKind.Null, first.GetProperty("studyWorkspaceId").ValueKind);
        Assert.Equal(JsonValueKind.Null, first.GetProperty("studyLessonId").ValueKind);
        Assert.Equal(JsonValueKind.Null, first.GetProperty("quizQuestionId").ValueKind);
        Assert.Equal(JsonValueKind.Null, first.GetProperty("quizQuestion").ValueKind);
        var prepContent = first.GetProperty("prepBankContent");
        Assert.Equal(
            ["modelAnswer", "rubricSignal", "source"],
            prepContent.EnumerateObject()
                .Select(property => property.Name)
                .Order(StringComparer.Ordinal)
                .ToList());
        Assert.Equal(expectedDotnet.ModelAnswer, prepContent.GetProperty("modelAnswer").GetString());
        Assert.Equal(expectedDotnet.RubricSignal, prepContent.GetProperty("rubricSignal").GetString());
        var prepSource = prepContent.GetProperty("source");
        Assert.Equal(
            ["publisher", "title", "url"],
            prepSource.EnumerateObject()
                .Select(property => property.Name)
                .Order(StringComparer.Ordinal)
                .ToList());
        Assert.Equal(expectedDotnet.Source.Title, prepSource.GetProperty("title").GetString());
        Assert.Equal(expectedDotnet.Source.Publisher, prepSource.GetProperty("publisher").GetString());
        Assert.Equal(expectedDotnet.Source.Url, prepSource.GetProperty("url").GetString());
        Assert.Equal(expectedSenior.Question, items[3].GetProperty("title").GetString());
        Assert.Equal(expectedAi.Question, items[1].GetProperty("title").GetString());
        Assert.DoesNotContain("private draft", queue.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("bookmark only", queue.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("\"answerDraft\"", queue.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("\"saved\"", queue.GetRawText(), StringComparison.Ordinal);

        // A completion older than the latest rating does not suppress the item.
        Assert.Equal(dotnetMid, items[2].GetProperty("itemKey").GetString());
        Assert.Contains(items, item => item.GetProperty("itemKey").GetString() == dotnetGc);
        var completed = await CompleteAsync(client, token, "prep_bank", dotnetJunior);
        Assert.Equal("prep_bank", completed.GetProperty("source").GetString());
        Assert.Equal(dotnetJunior, completed.GetProperty("itemKey").GetString());
        Assert.Equal(Base, completed.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddDays(2), completed.GetProperty("nextReviewAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Prep_bank_completion_suppression_replay_redue_clear_404_and_concurrency()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-prep-complete");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        const string key = "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1";
        const string secondKey = "dotnet-backend-engineer:dotnet.csharp-type-system:senior:1";
        await SeedPrepBankRowAsync(userId, Dotnet, key, "dotnet.csharp-type-system", PrepBankRatings.NeedsPractice, Base.AddHours(-1));
        await SeedPrepBankRowAsync(userId, Dotnet, secondKey, "dotnet.csharp-type-system", PrepBankRatings.NeedsPractice, Base.AddHours(-1));

        var consent = await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/settings/consent", token, null);
        Assert.Equal(HttpStatusCode.NoContent, consent.StatusCode);

        Assert.Equal(2, (await GetReviewAsync(client)).GetProperty("totalCount").GetInt32());
        var completed = await CompleteAsync(client, token, "prep_bank", $" {key} ");
        Assert.Equal(key, completed.GetProperty("itemKey").GetString());
        Assert.Equal(Base, completed.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddDays(2), completed.GetProperty("nextReviewAt").GetDateTimeOffset());

        var concurrent = await Task.WhenAll(
            ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/review/complete", token, new { source = "prep_bank", itemKey = secondKey }),
            ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/review/complete", token, new { source = "prep_bank", itemKey = secondKey }));
        foreach (var response in concurrent)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(secondKey, (await ApiClient.ReadJson(response)).GetProperty("itemKey").GetString());
        }

        Assert.Equal(0, (await GetReviewAsync(client)).GetProperty("totalCount").GetInt32());
        await WithUserDbAsync(userId, async db =>
        {
            Assert.Equal(2, await db.ReviewCompletions.CountAsync(Ct));
            return true;
        });

        clock.Now = Base.AddHours(1);
        var replay = await CompleteAsync(client, token, "prep_bank", key);
        Assert.Equal(Base, replay.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddDays(2), replay.GetProperty("nextReviewAt").GetDateTimeOffset());

        clock.Now = Base.AddDays(2);
        Assert.Equal(2, (await GetReviewAsync(client)).GetProperty("totalCount").GetInt32());
        var rescheduled = await CompleteAsync(client, token, "prep_bank", key);
        Assert.Equal(Base.AddDays(2), rescheduled.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddDays(4), rescheduled.GetProperty("nextReviewAt").GetDateTimeOffset());

        clock.Now = Base.AddDays(2).AddHours(1);
        await ExecuteUserDbAsync(userId, async db =>
        {
            var row = await db.PrepBankProgress.SingleAsync(item => item.QuestionId == key, Ct);
            row.RatedAt = clock.Now;
            row.UpdatedAt = clock.Now;
            await db.SaveChangesAsync(Ct);
        });
        var reDued = await GetReviewAsync(client);
        Assert.Equal(2, reDued.GetProperty("totalCount").GetInt32());
        var reDuedItem = reDued.GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("itemKey").GetString() == key);
        Assert.Equal(clock.Now, reDuedItem.GetProperty("dueAt").GetDateTimeOffset());
        var recompleted = await CompleteAsync(client, token, "prep_bank", key);
        Assert.Equal(clock.Now, recompleted.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(clock.Now.AddDays(2), recompleted.GetProperty("nextReviewAt").GetDateTimeOffset());

        await ExecuteUserDbAsync(userId, async db =>
        {
            var row = await db.PrepBankProgress.SingleAsync(item => item.QuestionId == key, Ct);
            row.Rating = PrepBankRatings.GotIt;
            await db.SaveChangesAsync(Ct);
        });
        var afterGotIt = await GetReviewAsync(client);
        Assert.Equal(1, afterGotIt.GetProperty("totalCount").GetInt32());
        await AssertNotFoundAsync(client, token, "prep_bank", key);

        await ExecuteUserDbAsync(userId, async db =>
        {
            var row = await db.PrepBankProgress.SingleAsync(item => item.QuestionId == secondKey, Ct);
            row.Rating = null;
            row.RatedAt = null;
            await db.SaveChangesAsync(Ct);
        });
        Assert.Equal(0, (await GetReviewAsync(client)).GetProperty("totalCount").GetInt32());
        await AssertNotFoundAsync(client, token, "prep_bank", secondKey);
        await AssertNotFoundAsync(client, token, "prep_bank", "dotnet-backend-engineer:dotnet.csharp-type-system:mid:1");
        await WithUserDbAsync(userId, async db =>
        {
            Assert.Equal(2, await db.ReviewCompletions.CountAsync(Ct));
            return true;
        });
    }

    [Fact]
    public async Task Prep_bank_stale_rows_unknown_ids_cross_user_and_orphans_are_ignored()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var emailA = UniqueEmail("review-prep-stale-a");
        var emailB = UniqueEmail("review-prep-stale-b");
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: emailB);
        var userIdA = await UserIdAsync(emailA);
        var userIdB = await UserIdAsync(emailB);

        const string validKey = "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1";
        const string unknownId = "dotnet-backend-engineer:dotnet.csharp-type-system:junior:9";
        const string retiredProfileId = "engineering-manager:engineering.people-management:junior:1";
        await SeedPrepBankRowAsync(userIdA, Dotnet, validKey, "dotnet.csharp-type-system", PrepBankRatings.NeedsPractice, Base.AddHours(-1));
        await SeedPrepBankRowAsync(userIdA, Dotnet, unknownId, "dotnet.csharp-type-system", PrepBankRatings.NeedsPractice, Base.AddHours(-1));
        await SeedPrepBankRowAsync(userIdA, "engineering-manager", retiredProfileId, "engineering.people-management", PrepBankRatings.NeedsPractice, Base.AddHours(-1));
        await SeedPrepBankCompletionAsync(userIdA, "ai-engineer:ai.llm-mechanics:junior:1", Base, Base.AddDays(2));

        Assert.Equal(0, (await GetReviewAsync(clientB)).GetProperty("totalCount").GetInt32());
        await AssertNotFoundAsync(clientB, tokenB, "prep_bank", validKey);

        await SetProfileLifecycleAsync("engineering-manager", "retired");
        try
        {
            var queueA = await GetReviewAsync(clientA);
            Assert.Equal(1, queueA.GetProperty("totalCount").GetInt32());
            var item = Assert.Single(queueA.GetProperty("items").EnumerateArray());
            Assert.Equal(validKey, item.GetProperty("itemKey").GetString());
            await AssertNotFoundAsync(clientA, tokenA, "prep_bank", unknownId);
            await AssertNotFoundAsync(clientA, tokenA, "prep_bank", retiredProfileId);
            await AssertNotFoundAsync(clientA, tokenA, "prep_bank", "ai-engineer:ai.llm-mechanics:junior:1");
            await AssertNotFoundAsync(clientA, tokenA, "prep_bank", "unknown:profile:junior:1");
        }
        finally
        {
            await SetProfileLifecycleAsync("engineering-manager", "active");
        }

        await WithUserDbAsync(userIdA, async db =>
        {
            Assert.Equal(1, await db.ReviewCompletions.CountAsync(Ct));
            return true;
        });
    }

    [Fact]
    public async Task Post_complete_validation_collects_errors_and_validates_shape()
    {
        using var host = factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host, email: UniqueEmail("review-validate"));

        await AssertValidationErrorsAsync(
            await PostRawAsync(client, token, "null"),
            ("source", "Choose a review item source."),
            ("itemKey", "Choose a review item."));

        Assert.Equal(HttpStatusCode.BadRequest, (await PostRawAsync(client, token, "{not-json")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostRawAsync(client, token, "")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostRawAsync(client, token, "{\"source\": 5, \"itemKey\": 5}")).StatusCode);

        foreach (var source in new[] { "", "  ", "other", "Drill", "Learning_Plan" })
        {
            await AssertValidationErrorsAsync(
                await ApiClient.SendAsync(
                    client,
                    HttpMethod.Post,
                    "/api/v1/review/complete",
                    token,
                    new { source, itemKey = Guid.NewGuid().ToString("D") }),
                ("source", "Choose a review item source."));
        }

        await AssertValidationErrorsAsync(
            await ApiClient.SendAsync(
                client, HttpMethod.Post, "/api/v1/review/complete", token, new { source = "drill", itemKey = "  " }),
            ("itemKey", "Choose a review item."));
        await AssertValidationErrorsAsync(
            await ApiClient.SendAsync(
                client, HttpMethod.Post, "/api/v1/review/complete", token, new { source = "drill", itemKey = new string('a', 201) }),
            ("itemKey", "Choose a review item."));

        foreach (var (source, itemKey) in new[]
                 {
                     ("drill", "a"),
                     ("drill", "a:b:c"),
                     ("prep_bank", "a:b:c"),
                     ("prep_bank", "a:b:Junior:1"),
                     ("prep_bank", "a:b:junior:0"),
                     ("prep_bank", "a:b:junior:1:extra"),
                     ("prep_bank", "a:b:junior:01"),
                     ("prep_bank", "a b:c:junior:1"),
                     ("learning_plan", "a:b"),
                     ("quiz_miss", "a:b"),
                     ("quiz_miss", "123"),
                 })
        {
            await AssertValidationErrorsAsync(
                await ApiClient.SendAsync(
                    client, HttpMethod.Post, "/api/v1/review/complete", token, new { source, itemKey }),
                ("itemKey", "Choose a review item."));
        }

        foreach (var malformed in new[] { "???", "a:b:c", "a:", "a b:c", "a:b c", "a:b:Junior:1" })
        {
            await AssertValidationErrorsAsync(
                await ApiClient.SendAsync(
                    client, HttpMethod.Post, "/api/v1/review/complete", token, new { source = "other", itemKey = malformed }),
                ("source", "Choose a review item source."),
                ("itemKey", "Choose a review item."));
        }

        foreach (var validKey in new[]
                 {
                     "a:b",
                     Guid.NewGuid().ToString("D"),
                     "dotnet-backend-engineer:dotnet.async-concurrency:junior:1",
                 })
        {
            await AssertValidationErrorsAsync(
                await ApiClient.SendAsync(
                    client, HttpMethod.Post, "/api/v1/review/complete", token, new { source = "other", itemKey = validKey }),
                ("source", "Choose a review item source."));
        }
    }

    [Fact]
    public async Task Post_complete_accepts_canonical_forms_trims_whitespace_and_echoes_canonical_key()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-canonical");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var planItemId = await SeedPlanItemAsync(userId, Dotnet, "dotnet.async-concurrency");
        await SeedInterviewEvidenceAsync(userId, Dotnet, "dotnet.async-concurrency", 8, Base.AddDays(-2));
        await SeedDrillRowAsync(userId, Ai, "ai-rag-retrieval-quality", "ai.retrieval-search", InterviewDrillRatings.NeedsPractice, Base.AddHours(-1));
        var canonicalPlanKey = planItemId.ToString("D").ToLowerInvariant();

        var bracedUppercase = $"  {{{planItemId.ToString("D").ToUpperInvariant()}}}  ";
        var planCompleted = await CompleteAsync(client, token, "learning_plan", bracedUppercase);
        Assert.Equal(canonicalPlanKey, planCompleted.GetProperty("itemKey").GetString());
        Assert.Equal(Base, planCompleted.GetProperty("completedAt").GetDateTimeOffset());

        var drillCompleted = await CompleteAsync(client, token, "drill", " ai-engineer:ai-rag-retrieval-quality ");
        Assert.Equal("ai-engineer:ai-rag-retrieval-quality", drillCompleted.GetProperty("itemKey").GetString());

        await WithUserDbAsync(userId, async db =>
        {
            var rows = await db.ReviewCompletions.AsNoTracking().ToListAsync(Ct);
            Assert.Contains(rows, row => row.Source == "learning_plan" && row.ItemKey == canonicalPlanKey);
            Assert.Contains(rows, row => row.Source == "drill" && row.ItemKey == "ai-engineer:ai-rag-retrieval-quality");
            return true;
        });
    }

    [Fact]
    public async Task Post_complete_returns_not_found_for_unknown_not_due_completed_other_profile_and_other_user_items()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var emailA = UniqueEmail("review-404-a");
        var emailB = UniqueEmail("review-404-b");
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: emailB);
        var userIdA = await UserIdAsync(emailA);

        await AssertNotFoundAsync(clientA, tokenA, "learning_plan", Guid.NewGuid().ToString("D"));

        var futureItemId = await SeedPlanItemAsync(userIdA, Dotnet, "dotnet.async-concurrency");
        await SeedInterviewEvidenceAsync(userIdA, Dotnet, "dotnet.async-concurrency", 8, Base);
        await AssertNotFoundAsync(clientA, tokenA, "learning_plan", futureItemId.ToString("D"));

        var notStartedId = await SeedPlanItemAsync(userIdA, Dotnet, "dotnet.csharp-type-system");
        await AssertNotFoundAsync(clientA, tokenA, "learning_plan", notStartedId.ToString("D"));

        var staleItemId = await SeedPlanItemAsync(userIdA, Dotnet, "dotnet.removed-key");
        await AssertNotFoundAsync(clientA, tokenA, "learning_plan", staleItemId.ToString("D"));

        var completedItemId = await SeedPlanItemAsync(userIdA, Dotnet, "dotnet.performance-reliability", status: "completed");
        await AssertNotFoundAsync(clientA, tokenA, "learning_plan", completedItemId.ToString("D"));

        var retiredItemId = await SeedPlanItemAsync(userIdA, Ai, "ai.retrieval-search");
        await SeedInterviewEvidenceAsync(userIdA, Ai, "ai.retrieval-search", 8, Base.AddDays(-2));
        await SetProfileLifecycleAsync(Ai, "retired");
        try
        {
            await AssertNotFoundAsync(clientA, tokenA, "learning_plan", retiredItemId.ToString("D"));
        }
        finally
        {
            await SetProfileLifecycleAsync(Ai, "active");
        }

        var (_, lessonId) = await SeedWorkspaceAndLessonAsync(userIdA, Dotnet, "dotnet.async-concurrency", "Lesson");
        await SeedAttemptAsync(userIdA, lessonId, Base.AddHours(-1), AnswersJson("q1", "q5"));
        await AssertNotFoundAsync(clientA, tokenA, "quiz_miss", $"{lessonId:D}:q2");
        await AssertNotFoundAsync(clientA, tokenA, "quiz_miss", $"{lessonId:D}:q5");
        var (_, noAttemptLessonId) = await SeedWorkspaceAndLessonAsync(userIdA, Dotnet, "dotnet.async-concurrency", "No attempt");
        await AssertNotFoundAsync(clientA, tokenA, "quiz_miss", $"{noAttemptLessonId:D}:q1");

        await AssertNotFoundAsync(clientA, tokenA, "drill", "ai-engineer:unknown-drill");
        await AssertNotFoundAsync(clientA, tokenA, "drill", "ai-engineer:ai-prompt-injection-support-agent");
        await SeedDrillRowAsync(userIdA, Ai, "ai-eval-release-decision", "ai.offline-online-evaluation", InterviewDrillRatings.Solid, Base.AddHours(-1));
        await AssertNotFoundAsync(clientA, tokenA, "drill", "ai-engineer:ai-eval-release-decision");

        await SeedDrillRowAsync(userIdA, Ai, "ai-rag-retrieval-quality", "ai.retrieval-search", InterviewDrillRatings.NeedsPractice, Base.AddHours(-1));
        await AssertNotFoundAsync(clientB, tokenB, "drill", "ai-engineer:ai-rag-retrieval-quality");
        await AssertNotFoundAsync(clientB, tokenB, "learning_plan", futureItemId.ToString("D"));
    }

    [Fact]
    public async Task Auth_antiforgery_and_onboarding_gate_apply_to_review_routes()
    {
        using var host = factory.WithConfig();
        using var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/review", Ct)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await ApiClient.SendAsync(
                anonymous,
                HttpMethod.Post,
                "/api/v1/review/complete",
                null,
                new { source = "drill", itemKey = "ai-engineer:ai-rag-retrieval-quality" })).StatusCode);

        var (client, token) = await ApiClient.SignedInAsync(host, email: UniqueEmail("review-auth"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/review", Ct)).StatusCode);
        var withoutToken = await PostRawAsync(client, null, "{\"source\":\"drill\",\"itemKey\":\"ai-engineer:ai-rag-retrieval-quality\"}");
        Assert.Equal(HttpStatusCode.BadRequest, withoutToken.StatusCode);
        Assert.Equal("application/problem+json", withoutToken.Content.Headers.ContentType?.MediaType);
        Assert.NotEqual(0, token.Length);

        var (onboardingClient, _) = await ApiClient.SignedInAsync(
            host,
            email: UniqueEmail("review-onboarding"),
            completeOnboarding: false);
        var blockedGet = await onboardingClient.GetAsync("/api/v1/review", Ct);
        Assert.Equal(HttpStatusCode.Forbidden, blockedGet.StatusCode);
        Assert.Equal("ONBOARDING_REQUIRED", (await ApiClient.ReadJson(blockedGet)).GetProperty("code").GetString());
        var blockedPost = await ApiClient.SendAsync(
            onboardingClient,
            HttpMethod.Post,
            "/api/v1/review/complete",
            null,
            new { source = "drill", itemKey = "ai-engineer:ai-rag-retrieval-quality" });
        Assert.Equal(HttpStatusCode.Forbidden, blockedPost.StatusCode);
        Assert.Equal("ONBOARDING_REQUIRED", (await ApiClient.ReadJson(blockedPost)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Concurrent_duplicate_completions_both_return_ok_and_leave_one_row()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-race");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        await SeedDrillRowAsync(userId, Ai, "ai-rag-retrieval-quality", "ai.retrieval-search", InterviewDrillRatings.NeedsPractice, Base.AddHours(-1));
        const string key = "ai-engineer:ai-rag-retrieval-quality";

        var responses = await Task.WhenAll(
            ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/review/complete", token, new { source = "drill", itemKey = key }),
            ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/review/complete", token, new { source = "drill", itemKey = key }));
        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await ApiClient.ReadJson(response);
            Assert.Equal("drill", body.GetProperty("source").GetString());
            Assert.Equal(key, body.GetProperty("itemKey").GetString());
        }

        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.ReviewCompletions.SingleAsync(Ct);
            Assert.Equal("drill", row.Source);
            Assert.Equal(key, row.ItemKey);
            Assert.Equal(Base, row.CompletedAt);
            Assert.Equal(Base.AddDays(2), row.NextReviewAt);
            return true;
        });
    }

    [Fact]
    public async Task Review_completion_writes_nothing_outside_review_completions()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-writes");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);

        var planItemId = await SeedPlanItemAsync(userId, Dotnet, "dotnet.async-concurrency");
        await SeedInterviewEvidenceAsync(userId, Dotnet, "dotnet.async-concurrency", 8, Base.AddDays(-2));
        var (_, lessonId) = await SeedWorkspaceAndLessonAsync(userId, Dotnet, "dotnet.async-concurrency", "Lesson");
        await SeedAttemptAsync(userId, lessonId, Base.AddHours(-1), AnswersJson("q1"));
        await SeedDrillRowAsync(userId, Ai, "ai-rag-retrieval-quality", "ai.retrieval-search", InterviewDrillRatings.NeedsPractice, Base.AddHours(-1));
        await SeedPrepBankRowAsync(
            userId,
            Dotnet,
            "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
            "dotnet.csharp-type-system",
            PrepBankRatings.NeedsPractice,
            Base.AddHours(-1));

        var before = await SnapshotCountsAsync(userId);
        await CompleteAsync(client, token, "learning_plan", planItemId.ToString("D"));
        await CompleteAsync(client, token, "quiz_miss", $"{lessonId:D}:q1");
        await CompleteAsync(client, token, "drill", "ai-engineer:ai-rag-retrieval-quality");
        await CompleteAsync(client, token, "prep_bank", "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1");
        var after = await SnapshotCountsAsync(userId);

        Assert.Equal(before, after);
        await WithUserDbAsync(userId, async db =>
        {
            Assert.Equal(4, await db.ReviewCompletions.CountAsync(Ct));
            var planRow = await db.LearningPlanItems.AsNoTracking().SingleAsync(row => row.Id == planItemId, Ct);
            Assert.Equal("active", planRow.Status);
            Assert.Null(planRow.CompletedAt);
            var drillRow = await db.InterviewDrillProgress.AsNoTracking().SingleAsync(Ct);
            Assert.Equal(InterviewDrillRatings.NeedsPractice, drillRow.Rating);
            Assert.Equal(Base.AddHours(-1), drillRow.UpdatedAt);
            var prepRow = await db.PrepBankProgress.AsNoTracking().SingleAsync(Ct);
            Assert.Equal(PrepBankRatings.NeedsPractice, prepRow.Rating);
            Assert.Equal(Base.AddHours(-1), prepRow.RatedAt);
            Assert.Equal(Base.AddHours(-1), prepRow.UpdatedAt);
            return true;
        });
    }

    [Fact]
    public async Task Export_and_delete_all_cover_review_completions_orphans_and_other_users()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClockAndDocumentFakes(clock);
        var emailA = UniqueEmail("review-lifecycle-a");
        var emailB = UniqueEmail("review-lifecycle-b");
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: emailB);
        var userIdA = await UserIdAsync(emailA);
        var userIdB = await UserIdAsync(emailB);

        await SeedDrillRowAsync(userIdA, Ai, "ai-prompt-injection-support-agent", "ai.prompt-injection-privacy", InterviewDrillRatings.NeedsPractice, Base.AddHours(-2));
        await SeedDrillRowAsync(userIdA, Ai, "ai-rag-retrieval-quality", "ai.retrieval-search", InterviewDrillRatings.NeedsPractice, Base.AddHours(-1));
        var planItemId = await SeedPlanItemAsync(userIdA, Dotnet, "dotnet.async-concurrency");
        await SeedInterviewEvidenceAsync(userIdA, Dotnet, "dotnet.async-concurrency", 8, Base.AddDays(-2));
        await SeedDrillRowAsync(userIdB, "engineering-manager", "em-delivery-risk", "engineering.delivery-risk", InterviewDrillRatings.NeedsPractice, Base.AddHours(-1));

        await CompleteAsync(clientA, tokenA, "drill", "ai-engineer:ai-prompt-injection-support-agent");
        await CompleteAsync(clientA, tokenA, "drill", "ai-engineer:ai-rag-retrieval-quality");
        var canonicalPlanKey = planItemId.ToString("D").ToLowerInvariant();
        await CompleteAsync(clientA, tokenA, "learning_plan", canonicalPlanKey);
        await CompleteAsync(clientB, tokenB, "drill", "engineering-manager:em-delivery-risk");

        var exportA = await clientA.GetAsync("/api/v1/account/export", Ct);
        Assert.Equal(HttpStatusCode.OK, exportA.StatusCode);
        var exportAText = await exportA.Content.ReadAsStringAsync(Ct);
        var drillProgressIndex = exportAText.IndexOf("\"interviewDrillProgress\"", StringComparison.Ordinal);
        var completionsIndex = exportAText.IndexOf("\"reviewCompletions\"", StringComparison.Ordinal);
        var ledgerIndex = exportAText.IndexOf("\"usageLedger\"", StringComparison.Ordinal);
        Assert.True(drillProgressIndex >= 0 && completionsIndex > drillProgressIndex && ledgerIndex > completionsIndex);
        var completionRowsA = JsonDocument.Parse(exportAText).RootElement
            .GetProperty("reviewCompletions").EnumerateArray().ToList();
        Assert.Equal(3, completionRowsA.Count);
        Assert.Equal(
            ["drill", "drill", "learning_plan"],
            completionRowsA.Select(row => row.GetProperty("source").GetString()).ToList());
        Assert.Equal(
            [
                "ai-engineer:ai-prompt-injection-support-agent",
                "ai-engineer:ai-rag-retrieval-quality",
                canonicalPlanKey,
            ],
            completionRowsA.Select(row => row.GetProperty("itemKey").GetString()).ToList());
        Assert.DoesNotContain("engineering-manager:em-delivery-risk", exportAText, StringComparison.Ordinal);

        var exportB = await clientB.GetAsync("/api/v1/account/export", Ct);
        var exportBText = await exportB.Content.ReadAsStringAsync(Ct);
        var completionRowsB = JsonDocument.Parse(exportBText).RootElement
            .GetProperty("reviewCompletions").EnumerateArray().ToList();
        var completionRowB = Assert.Single(completionRowsB);
        Assert.Equal("engineering-manager:em-delivery-risk", completionRowB.GetProperty("itemKey").GetString());
        Assert.DoesNotContain(canonicalPlanKey, exportBText, StringComparison.Ordinal);
        Assert.DoesNotContain("ai-engineer:ai-rag-retrieval-quality", exportBText, StringComparison.Ordinal);

        await ExecuteUserDbAsync(userIdA, async db =>
        {
            await db.InterviewDrillProgress.ExecuteDeleteAsync(Ct);
            await db.LearningPlanItems.ExecuteDeleteAsync(Ct);
        });
        Assert.Equal(0, (await GetReviewAsync(clientA)).GetProperty("totalCount").GetInt32());
        await AssertNotFoundAsync(clientA, tokenA, "drill", "ai-engineer:ai-rag-retrieval-quality");
        await WithUserDbAsync(userIdA, async db =>
        {
            Assert.Equal(3, await db.ReviewCompletions.CountAsync(Ct));
            return true;
        });

        var deleted = await ApiClient.SendAsync(clientA, HttpMethod.Delete, "/api/v1/data", tokenA, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await WithUserDbAsync(userIdA, async db =>
        {
            Assert.Equal(0, await db.ReviewCompletions.CountAsync(Ct));
            return true;
        });
        await WithUserDbAsync(userIdB, async db =>
        {
            Assert.Equal(1, await db.ReviewCompletions.CountAsync(Ct));
            return true;
        });
    }

    [Fact]
    public async Task Account_deletion_cascades_review_completions()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClockAndDocumentFakes(clock);
        var email = UniqueEmail("review-account");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        await SeedDrillRowAsync(userId, Ai, "ai-rag-retrieval-quality", "ai.retrieval-search", InterviewDrillRatings.NeedsPractice, Base.AddHours(-1));
        await CompleteAsync(client, token, "drill", "ai-engineer:ai-rag-retrieval-quality");
        await WithUserDbAsync(userId, async db =>
        {
            Assert.Equal(1, await db.ReviewCompletions.CountAsync(Ct));
            return true;
        });

        var deleted = await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/account", token, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await WithUserDbAsync(userId, async db =>
        {
            Assert.Equal(0, await db.ReviewCompletions.CountAsync(Ct));
            return true;
        });
    }

    [Fact]
    public async Task Glossary_needs_practice_terms_are_due_and_other_states_are_ignored()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-glossary-due");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);

        await SeedGlossaryRowAsync(
            userId, "ai-retrieval-search", GlossaryTermRatings.NeedsPractice, Base.AddHours(-3));
        await SeedGlossaryRowAsync(
            userId, "ai-llm-mechanics", GlossaryTermRatings.NeedsPractice, Base.AddHours(-2), saved: true);
        await SeedGlossaryRowAsync(
            userId, "ai-model-selection-cost", GlossaryTermRatings.GotIt, Base.AddHours(-2));
        await SeedGlossaryRowAsync(userId, "ai-rag-ingestion-chunking", null, null, saved: true);
        await SeedGlossaryRowAsync(
            userId, "stale-old-term", GlossaryTermRatings.NeedsPractice, Base.AddHours(-2));

        var firstTitle = await GlossaryTermAsync(client, "ai-retrieval-search");
        var secondTitle = await GlossaryTermAsync(client, "ai-llm-mechanics");
        var queue = await GetReviewAsync(client);
        Assert.Equal(2, queue.GetProperty("totalCount").GetInt32());
        var counts = queue.GetProperty("counts");
        Assert.Equal(0, counts.GetProperty("learningPlan").GetInt32());
        Assert.Equal(0, counts.GetProperty("quizMiss").GetInt32());
        Assert.Equal(0, counts.GetProperty("drill").GetInt32());
        Assert.Equal(0, counts.GetProperty("prepBank").GetInt32());
        Assert.Equal(2, counts.GetProperty("glossary").GetInt32());
        Assert.Equal(2, counts.GetProperty("total").GetInt32());

        var items = queue.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, items.Count);
        var first = items[0];
        Assert.Equal("glossary", first.GetProperty("source").GetString());
        Assert.Equal("ai-retrieval-search", first.GetProperty("itemKey").GetString());
        Assert.Equal(firstTitle, first.GetProperty("title").GetString());
        Assert.Equal("Rated Needs practice.", first.GetProperty("description").GetString());
        Assert.Equal(Base.AddHours(-3), first.GetProperty("dueAt").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, first.GetProperty("profileKey").ValueKind);
        Assert.Equal(JsonValueKind.Null, first.GetProperty("profileDisplayName").ValueKind);
        Assert.Equal(JsonValueKind.Null, first.GetProperty("competencyKey").ValueKind);
        Assert.Equal(JsonValueKind.Null, first.GetProperty("competencyDisplayName").ValueKind);
        Assert.Equal(JsonValueKind.Null, first.GetProperty("drillId").ValueKind);
        Assert.Equal(JsonValueKind.Null, first.GetProperty("studyWorkspaceId").ValueKind);
        Assert.Equal(JsonValueKind.Null, first.GetProperty("studyLessonId").ValueKind);
        Assert.Equal(JsonValueKind.Null, first.GetProperty("quizQuestionId").ValueKind);
        Assert.Equal(JsonValueKind.Null, first.GetProperty("quizQuestion").ValueKind);
        Assert.Equal(JsonValueKind.Null, first.GetProperty("prepBankContent").ValueKind);
        Assert.Equal("ai-llm-mechanics", items[1].GetProperty("itemKey").GetString());
        Assert.Equal(secondTitle, items[1].GetProperty("title").GetString());
        Assert.Equal(Base.AddHours(-2), items[1].GetProperty("dueAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Glossary_completion_sets_two_day_review_suppresses_replay_and_never_mutates_progress()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-glossary-complete");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        const string termId = "ai-llm-mechanics";
        await SeedGlossaryRowAsync(
            userId, termId, GlossaryTermRatings.NeedsPractice, Base.AddHours(-1), saved: true);

        var completed = await CompleteAsync(client, token, "glossary", $" {termId} ");
        Assert.Equal("glossary", completed.GetProperty("source").GetString());
        Assert.Equal(termId, completed.GetProperty("itemKey").GetString());
        Assert.Equal(Base, completed.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddDays(2), completed.GetProperty("nextReviewAt").GetDateTimeOffset());

        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.GlossaryTermProgresses.SingleAsync(Ct);
            Assert.Equal(GlossaryTermRatings.NeedsPractice, row.Rating);
            Assert.Equal(Base.AddHours(-1), row.RatedAt);
            Assert.True(row.Saved);
            Assert.Equal(Base.AddHours(-1), row.UpdatedAt);
            return true;
        });
        Assert.Equal(0, (await GetReviewAsync(client)).GetProperty("totalCount").GetInt32());

        clock.Now = Base.AddHours(1);
        var replay = await CompleteAsync(client, token, "glossary", termId);
        Assert.Equal(Base, replay.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddDays(2), replay.GetProperty("nextReviewAt").GetDateTimeOffset());

        clock.Now = Base.AddDays(1);
        var savedToggle = await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/glossary-progress/{termId}",
            token,
            new { rating = "needs-practice", saved = false });
        Assert.Equal(HttpStatusCode.OK, savedToggle.StatusCode);
        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.GlossaryTermProgresses.SingleAsync(Ct);
            Assert.Equal(Base.AddHours(-1), row.RatedAt);
            Assert.False(row.Saved);
            return true;
        });
        Assert.Equal(0, (await GetReviewAsync(client)).GetProperty("totalCount").GetInt32());
        var replayAfterSave = await CompleteAsync(client, token, "glossary", termId);
        Assert.Equal(Base, replayAfterSave.GetProperty("completedAt").GetDateTimeOffset());

        var gotIt = await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/glossary-progress/{termId}",
            token,
            new { rating = "got-it", saved = false });
        Assert.Equal(HttpStatusCode.OK, gotIt.StatusCode);
        await AssertNotFoundAsync(client, token, "glossary", termId);

        var cleared = await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/glossary-progress/{termId}",
            token,
            new { rating = (string?)null, saved = false });
        Assert.Equal(HttpStatusCode.OK, cleared.StatusCode);
        await AssertNotFoundAsync(client, token, "glossary", termId);

        var reRated = await ApiClient.SendAsync(
            client,
            HttpMethod.Put,
            $"/api/v1/glossary-progress/{termId}",
            token,
            new { rating = "needs-practice", saved = false });
        Assert.Equal(HttpStatusCode.OK, reRated.StatusCode);
        var dueAgain = await GetReviewAsync(client);
        Assert.Equal(1, dueAgain.GetProperty("totalCount").GetInt32());
        var dueItem = Assert.Single(dueAgain.GetProperty("items").EnumerateArray());
        Assert.Equal(termId, dueItem.GetProperty("itemKey").GetString());
        Assert.Equal(Base.AddDays(1), dueItem.GetProperty("dueAt").GetDateTimeOffset());

        var secondCompletion = await CompleteAsync(client, token, "glossary", termId);
        Assert.Equal(Base.AddDays(1), secondCompletion.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddDays(3), secondCompletion.GetProperty("nextReviewAt").GetDateTimeOffset());

        clock.Now = Base.AddDays(3);
        Assert.Equal(1, (await GetReviewAsync(client)).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Glossary_completion_covers_cross_user_stale_validation_and_antiforgery()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var emailA = UniqueEmail("review-glossary-a");
        var emailB = UniqueEmail("review-glossary-b");
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, email: emailB);
        var userIdA = await UserIdAsync(emailA);
        await SeedGlossaryRowAsync(
            userIdA, "ai-llm-mechanics", GlossaryTermRatings.NeedsPractice, Base.AddHours(-1));
        await SeedGlossaryRowAsync(
            userIdA, "stale-old-term", GlossaryTermRatings.NeedsPractice, Base.AddHours(-1));

        await AssertNotFoundAsync(clientB, tokenB, "glossary", "ai-llm-mechanics");
        await AssertNotFoundAsync(clientA, tokenA, "glossary", "unknown-term");
        await AssertNotFoundAsync(clientA, tokenA, "glossary", "stale-old-term");

        foreach (var invalidKey in new[] { "Async-Await", "async:await", "async--await", "   " })
        {
            await AssertValidationErrorsAsync(
                await PostRawAsync(
                    clientA,
                    tokenA,
                    JsonSerializer.Serialize(new { source = "glossary", itemKey = invalidKey })),
                ("itemKey", "Choose a review item."));
        }

        await AssertValidationErrorsAsync(
            await PostRawAsync(
                clientA,
                tokenA,
                JsonSerializer.Serialize(new { source = "Glossary", itemKey = "ai-llm-mechanics" })),
            ("source", "Choose a review item source."));

        var noToken = await PostRawAsync(
            clientA,
            null,
            JsonSerializer.Serialize(new { source = "glossary", itemKey = "ai-llm-mechanics" }));
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);

        var completed = await CompleteAsync(clientA, tokenA, " glossary ", " ai-llm-mechanics ");
        Assert.Equal("glossary", completed.GetProperty("source").GetString());
        Assert.Equal("ai-llm-mechanics", completed.GetProperty("itemKey").GetString());
    }

    [Fact]
    public async Task Glossary_review_is_key_free_concurrent_safe_and_selected_fifth_in_round_robin()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-glossary-five");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var consent = await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/settings/consent", token, null);
        Assert.Equal(HttpStatusCode.NoContent, consent.StatusCode);

        await SeedPlanItemAsync(userId, Dotnet, "dotnet.async-concurrency");
        await SeedInterviewEvidenceAsync(userId, Dotnet, "dotnet.async-concurrency", 8, Base.AddDays(-5));
        var (_, lessonId) = await SeedWorkspaceAndLessonAsync(userId, Dotnet, "dotnet.async-concurrency", "Lesson");
        await SeedAttemptAsync(userId, lessonId, Base.AddHours(-1), AnswersJson("q1"));
        await SeedDrillRowAsync(
            userId, Ai, "ai-rag-retrieval-quality", "ai.retrieval-search", InterviewDrillRatings.NeedsPractice, Base.AddHours(-3));
        const string prepKey = "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1";
        await SeedPrepBankRowAsync(
            userId, Dotnet, prepKey, "dotnet.csharp-type-system", PrepBankRatings.NeedsPractice, Base.AddHours(-3));
        await SeedGlossaryRowAsync(
            userId, "ai-llm-mechanics", GlossaryTermRatings.NeedsPractice, Base.AddHours(-2));

        var queue = await GetReviewAsync(client);
        Assert.Equal(5, queue.GetProperty("totalCount").GetInt32());
        var counts = queue.GetProperty("counts");
        Assert.Equal(1, counts.GetProperty("learningPlan").GetInt32());
        Assert.Equal(1, counts.GetProperty("quizMiss").GetInt32());
        Assert.Equal(1, counts.GetProperty("drill").GetInt32());
        Assert.Equal(1, counts.GetProperty("prepBank").GetInt32());
        Assert.Equal(1, counts.GetProperty("glossary").GetInt32());
        Assert.Equal(5, counts.GetProperty("total").GetInt32());
        var items = queue.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(
            ["learning_plan", "quiz_miss", "drill", "prep_bank", "glossary"],
            items.Select(item => item.GetProperty("source").GetString()).ToList());
        Assert.Equal("ai-llm-mechanics", items[4].GetProperty("itemKey").GetString());

        var responses = await Task.WhenAll(
            ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                "/api/v1/review/complete",
                token,
                new { source = "glossary", itemKey = "ai-llm-mechanics" }),
            ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                "/api/v1/review/complete",
                token,
                new { source = "glossary", itemKey = "ai-llm-mechanics" }));
        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await ApiClient.ReadJson(response);
            Assert.Equal("ai-llm-mechanics", body.GetProperty("itemKey").GetString());
        }

        await WithUserDbAsync(userId, async db =>
        {
            var completion = await db.ReviewCompletions.SingleAsync(
                row => row.Source == "glossary" && row.ItemKey == "ai-llm-mechanics", Ct);
            Assert.Equal(Base, completion.CompletedAt);
            Assert.Equal(Base.AddDays(2), completion.NextReviewAt);
            return true;
        });
    }

    [Fact]
    public async Task Explain_back_weak_latest_attempt_is_due_immediately_with_content()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-explain-weak");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var (workspaceId, lessonId) = await SeedWorkspaceAndLessonAsync(
            userId, Dotnet, "dotnet.async-concurrency", "Lesson EB", explainBackJson: ExplainBackJson);
        await SeedExplainBackAttemptAsync(userId, lessonId, "e1", 1, 3, Base);

        var queue = await GetReviewAsync(client);
        Assert.Equal(1, queue.GetProperty("totalCount").GetInt32());
        var counts = queue.GetProperty("counts");
        Assert.Equal(1, counts.GetProperty("explainBack").GetInt32());
        Assert.Equal(1, counts.GetProperty("total").GetInt32());
        var item = Assert.Single(queue.GetProperty("items").EnumerateArray());
        Assert.Equal("explain_back", item.GetProperty("source").GetString());
        Assert.Equal($"{lessonId:D}:e1", item.GetProperty("itemKey").GetString());
        Assert.Equal("Lesson EB", item.GetProperty("title").GetString());
        Assert.Equal("Key points missed in your latest explanation.", item.GetProperty("description").GetString());
        Assert.Equal(Base, item.GetProperty("dueAt").GetDateTimeOffset());
        Assert.Equal(workspaceId, item.GetProperty("studyWorkspaceId").GetGuid());
        Assert.Equal(lessonId, item.GetProperty("studyLessonId").GetGuid());
        Assert.Equal("e1", item.GetProperty("explainBackPromptId").GetString());
        var content = item.GetProperty("explainBackContent");
        Assert.Equal("Explain caching", content.GetProperty("prompt").GetString());
        Assert.Equal(
            ["Stores results", "Cuts latency", "Needs invalidation"],
            content.GetProperty("keyPoints").EnumerateArray().Select(point => point.GetString()).ToList());
        Assert.Equal("Caching keeps results.", content.GetProperty("modelAnswer").GetString());
    }

    [Fact]
    public async Task Explain_back_strong_latest_attempt_is_not_due()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-explain-strong");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var (_, lessonId) = await SeedWorkspaceAndLessonAsync(
            userId, Dotnet, "dotnet.async-concurrency", "Lesson EB", explainBackJson: ExplainBackJson);
        await SeedExplainBackAttemptAsync(userId, lessonId, "e1", 1, 3, Base.AddMinutes(-1));
        await SeedExplainBackAttemptAsync(userId, lessonId, "e1", 3, 3, Base);

        var queue = await GetReviewAsync(client);
        Assert.Equal(0, queue.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, queue.GetProperty("counts").GetProperty("explainBack").GetInt32());
        Assert.Empty(queue.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Explain_back_completion_suppresses_for_two_days_and_newer_weak_attempt_redues()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-explain-complete");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var (_, lessonId) = await SeedWorkspaceAndLessonAsync(
            userId, Dotnet, "dotnet.async-concurrency", "Lesson EB", explainBackJson: ExplainBackJson);
        await SeedExplainBackAttemptAsync(userId, lessonId, "e1", 1, 3, Base);
        var key = $"{lessonId:D}:e1";

        var completed = await CompleteAsync(client, token, "explain_back", key);
        Assert.Equal("explain_back", completed.GetProperty("source").GetString());
        Assert.Equal(key, completed.GetProperty("itemKey").GetString());
        Assert.Equal(Base, completed.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddDays(2), completed.GetProperty("nextReviewAt").GetDateTimeOffset());

        clock.Now = Base.AddHours(1);
        var replay = await CompleteAsync(client, token, "explain_back", key);
        Assert.Equal(Base, replay.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddDays(2), replay.GetProperty("nextReviewAt").GetDateTimeOffset());

        clock.Now = Base.AddDays(1);
        Assert.Equal(0, (await GetReviewAsync(client)).GetProperty("totalCount").GetInt32());

        clock.Now = Base.AddDays(2);
        var dueAgain = await GetReviewAsync(client);
        Assert.Equal(1, dueAgain.GetProperty("totalCount").GetInt32());
        var dueItem = Assert.Single(dueAgain.GetProperty("items").EnumerateArray());
        Assert.Equal(key, dueItem.GetProperty("itemKey").GetString());

        var recompleted = await CompleteAsync(client, token, "explain_back", key);
        Assert.Equal(Base.AddDays(2), recompleted.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddDays(4), recompleted.GetProperty("nextReviewAt").GetDateTimeOffset());

        var newerWeakAt = Base.AddDays(2).AddMinutes(1);
        clock.Now = newerWeakAt;
        await SeedExplainBackAttemptAsync(userId, lessonId, "e1", 1, 3, newerWeakAt);
        var reDue = await GetReviewAsync(client);
        Assert.Equal(1, reDue.GetProperty("totalCount").GetInt32());
        var reDueItem = Assert.Single(reDue.GetProperty("items").EnumerateArray());
        Assert.Equal(key, reDueItem.GetProperty("itemKey").GetString());
        Assert.Equal(newerWeakAt, reDueItem.GetProperty("dueAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Explain_back_stale_prompts_are_skipped()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-explain-stale");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var (_, lessonId) = await SeedWorkspaceAndLessonAsync(
            userId, Dotnet, "dotnet.async-concurrency", "Lesson EB", explainBackJson: ExplainBackJson);
        await SeedExplainBackAttemptAsync(userId, lessonId, "e9", 1, 3, Base);
        var (_, oneKeyLessonId) = await SeedWorkspaceAndLessonAsync(
            userId,
            Dotnet,
            "dotnet.async-concurrency",
            "Lesson one key",
            explainBackJson: """
                [{"id":"e1","prompt":"Explain one","keyPoints":["Only one"],"modelAnswer":"Answer.","citations":[]}]
                """);
        await SeedExplainBackAttemptAsync(userId, oneKeyLessonId, "e1", 1, 2, Base);

        var queue = await GetReviewAsync(client);
        Assert.Equal(0, queue.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, queue.GetProperty("counts").GetProperty("explainBack").GetInt32());
        Assert.Empty(queue.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Explain_back_completion_404s()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-explain-404");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var (_, lessonId) = await SeedWorkspaceAndLessonAsync(
            userId,
            Dotnet,
            "dotnet.async-concurrency",
            "Lesson EB",
            explainBackJson: """
                [{"id":"e1","prompt":"Explain caching","keyPoints":["A","B"],"modelAnswer":"M.","citations":[]},{"id":"e2","prompt":"Explain queues","keyPoints":["A","B"],"modelAnswer":"M.","citations":[]},{"id":"e3","prompt":"Explain one","keyPoints":["Only one"],"modelAnswer":"M.","citations":[]}]
                """);
        await SeedExplainBackAttemptAsync(userId, lessonId, "e1", 1, 2, Base);
        await SeedExplainBackAttemptAsync(userId, lessonId, "e3", 1, 2, Base);
        var (_, strongLessonId) = await SeedWorkspaceAndLessonAsync(
            userId, Dotnet, "dotnet.async-concurrency", "Lesson strong", explainBackJson: ExplainBackJson);
        await SeedExplainBackAttemptAsync(userId, strongLessonId, "e1", 3, 3, Base);

        await AssertNotFoundAsync(client, token, "explain_back", $"{Guid.NewGuid():D}:e1");
        await AssertNotFoundAsync(client, token, "explain_back", $"{lessonId:D}:e9");
        await AssertNotFoundAsync(client, token, "explain_back", $"{lessonId:D}:e3");
        await AssertNotFoundAsync(client, token, "explain_back", $"{lessonId:D}:e2");
        await AssertNotFoundAsync(client, token, "explain_back", $"{strongLessonId:D}:e1");

        var invalidKey = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/review/complete",
            token,
            new { source = "explain_back", itemKey = $"{lessonId:D}:q1" });
        await AssertValidationErrorsAsync(invalidKey, ("itemKey", "Choose a review item."));
    }

    [Fact]
    public async Task Explain_back_counts_and_cap_round_robin()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-explain-cap");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var (_, quizLessonId) = await SeedWorkspaceAndLessonAsync(
            userId, Dotnet, "dotnet.async-concurrency", "Quiz lesson");
        await SeedAttemptAsync(userId, quizLessonId, Base.AddHours(-1), AnswersJson("q1"));
        for (var index = 0; index < 3; index++)
        {
            var (_, lessonId) = await SeedWorkspaceAndLessonAsync(
                userId, Dotnet, "dotnet.async-concurrency", $"Lesson {index}", explainBackJson: ExplainBackJson);
            await SeedExplainBackAttemptAsync(userId, lessonId, "e1", 1, 3, Base.AddHours(-1));
            await SeedExplainBackAttemptAsync(userId, lessonId, "e2", 1, 2, Base.AddHours(-1));
        }

        var queue = await GetReviewAsync(client);
        var counts = queue.GetProperty("counts");
        Assert.Equal(1, counts.GetProperty("quizMiss").GetInt32());
        Assert.Equal(6, counts.GetProperty("explainBack").GetInt32());
        Assert.Equal(7, counts.GetProperty("total").GetInt32());
        Assert.Equal(7, queue.GetProperty("totalCount").GetInt32());
        var items = queue.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(5, items.Count);
        Assert.Equal("quiz_miss", items[0].GetProperty("source").GetString());
    }

    [Fact]
    public async Task Queue_counts_and_cap_with_all_sources()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-all-sources");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);

        await SeedPlanItemAsync(userId, Dotnet, "dotnet.performance-reliability");
        await SeedInterviewEvidenceAsync(userId, Dotnet, "dotnet.performance-reliability", 8, Base.AddDays(-4));

        var (_, quizLessonId) = await SeedWorkspaceAndLessonAsync(
            userId, Dotnet, "dotnet.async-concurrency", "Quiz lesson");
        await SeedAttemptAsync(userId, quizLessonId, Base.AddHours(-1), AnswersJson("q1"));

        await SeedDrillRowAsync(
            userId,
            Ai,
            "ai-rag-retrieval-quality",
            "ai.retrieval-search",
            InterviewDrillRatings.NeedsPractice,
            Base.AddHours(-3));

        const string prepBankKey = "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1";
        await SeedPrepBankRowAsync(
            userId,
            Dotnet,
            prepBankKey,
            "dotnet.csharp-type-system",
            PrepBankRatings.NeedsPractice,
            Base.AddHours(-3));

        await SeedGlossaryRowAsync(
            userId,
            "ai-llm-mechanics",
            GlossaryTermRatings.NeedsPractice,
            Base.AddHours(-3));

        var (_, explainBackLessonId) = await SeedWorkspaceAndLessonAsync(
            userId,
            Dotnet,
            "dotnet.async-concurrency",
            "Explain back lesson",
            explainBackJson: ExplainBackJson);
        await SeedExplainBackAttemptAsync(userId, explainBackLessonId, "e1", 1, 3, Base.AddHours(-1));

        await SeedCodingAttemptAsync(userId, "distinct-in-order", "failed", 2, 5, Base.AddHours(-2));
        await SeedCodingAttemptAsync(userId, "chunk-by-size", "compile_error", 0, 0, Base.AddHours(-1));

        foreach (var (question, at) in new[]
                 {
                     ("Question one?", Base.AddHours(-2)),
                     ("Question two?", Base.AddHours(-1)),
                 })
        {
            var (interviewId, turnId, profileId, versionId) = await SeedEndedInterviewAsync(userId, Dotnet);
            await SeedPracticeDrillAsync(
                userId,
                interviewId,
                turnId,
                profileId,
                versionId,
                question,
                "dotnet.async-concurrency",
                "evaluated",
                WeakDrillEvaluationJson((6, true), (7, true)),
                at);
        }

        var queue = await GetReviewAsync(client);
        Assert.Equal(10, queue.GetProperty("totalCount").GetInt32());
        var counts = queue.GetProperty("counts");
        Assert.Equal(1, counts.GetProperty("learningPlan").GetInt32());
        Assert.Equal(1, counts.GetProperty("quizMiss").GetInt32());
        Assert.Equal(1, counts.GetProperty("drill").GetInt32());
        Assert.Equal(1, counts.GetProperty("prepBank").GetInt32());
        Assert.Equal(1, counts.GetProperty("glossary").GetInt32());
        Assert.Equal(1, counts.GetProperty("explainBack").GetInt32());
        Assert.Equal(2, counts.GetProperty("codingAttempt").GetInt32());
        Assert.Equal(2, counts.GetProperty("practiceDrill").GetInt32());
        Assert.Equal(10, counts.GetProperty("total").GetInt32());
        var items = queue.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(5, items.Count);
        Assert.Equal(
            ["learning_plan", "quiz_miss", "drill", "prep_bank", "glossary"],
            items.Select(item => item.GetProperty("source").GetString()).ToList());
    }

    [Fact]
    public async Task Drill_ratings_in_review_climb_the_ladder_reset_on_a_miss_and_skip_keeps_the_step()
    {
        var clock = new MutableTimeProvider(Base);
        // The clock moves past the 7-day session, and this test is not about sign-in expiry.
        using var host = HostWithClock(clock, ("Authentication:SlidingExpirationDays", "30"));
        var email = UniqueEmail("review-ladder-drill");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        const string key = "ai-engineer:ai-rag-retrieval-quality";
        await SeedDrillRowAsync(userId, Ai, "ai-rag-retrieval-quality", "ai.retrieval-search", InterviewDrillRatings.NeedsPractice, Base.AddHours(-2));
        Assert.Equal(1, (await GetReviewAsync(client)).GetProperty("totalCount").GetInt32());

        // Base is 17:00 on 21 Dec in Manila; due dates fall on Manila midnights.
        var dec24 = new DateTimeOffset(2026, 12, 23, 16, 0, 0, TimeSpan.Zero);
        var solid = await ReviewActionAsync(client, token, new { source = "drill", itemKey = key, rating = "solid" });
        Assert.Equal(Base, solid.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(dec24, solid.GetProperty("nextReviewAt").GetDateTimeOffset());
        Assert.Equal(1, solid.GetProperty("step").GetInt32());
        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.InterviewDrillProgress.SingleAsync(Ct);
            Assert.Equal(InterviewDrillRatings.Solid, row.Rating);
            Assert.Equal(Base, row.UpdatedAt);
            return true;
        });

        var afterSolid = await GetReviewAsync(client);
        Assert.Equal(0, afterSolid.GetProperty("totalCount").GetInt32());
        Assert.Equal(dec24, afterSolid.GetProperty("nextReviewAt").GetDateTimeOffset());
        Assert.True(afterSolid.GetProperty("hasReviewHistory").GetBoolean());

        var replay = await ReviewActionAsync(client, token, new { source = "drill", itemKey = key, rating = "solid" });
        Assert.Equal(1, replay.GetProperty("step").GetInt32());
        Assert.Equal(dec24, replay.GetProperty("nextReviewAt").GetDateTimeOffset());
        await AssertReviewNotFoundAsync(await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/review/complete", token, new { source = "drill", itemKey = key, rating = "strong" }));

        clock.Now = dec24;
        var dueSolid = Assert.Single((await GetReviewAsync(client)).GetProperty("items").EnumerateArray());
        Assert.Equal("Rated Solid. Recall it again to keep it fresh.", dueSolid.GetProperty("description").GetString());
        Assert.Equal(dec24, dueSolid.GetProperty("dueAt").GetDateTimeOffset());

        var dec31 = new DateTimeOffset(2026, 12, 30, 16, 0, 0, TimeSpan.Zero);
        var strong = await ReviewActionAsync(client, token, new { source = "drill", itemKey = key, rating = "strong" });
        Assert.Equal(2, strong.GetProperty("step").GetInt32());
        Assert.Equal(dec31, strong.GetProperty("nextReviewAt").GetDateTimeOffset());

        clock.Now = dec31;
        var jan1 = new DateTimeOffset(2026, 12, 31, 16, 0, 0, TimeSpan.Zero);
        var missed = await ReviewActionAsync(client, token, new { source = "drill", itemKey = key, rating = "needs-practice" });
        Assert.Equal(0, missed.GetProperty("step").GetInt32());
        Assert.Equal(jan1, missed.GetProperty("nextReviewAt").GetDateTimeOffset());
        Assert.Equal(0, (await GetReviewAsync(client)).GetProperty("totalCount").GetInt32());

        clock.Now = jan1;
        var skipped = await ReviewActionAsync(client, token, new { source = "drill", itemKey = key, outcome = "skip" });
        Assert.Equal(0, skipped.GetProperty("step").GetInt32());
        Assert.Equal(jan1.AddDays(1), skipped.GetProperty("nextReviewAt").GetDateTimeOffset());
        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.InterviewDrillProgress.SingleAsync(Ct);
            Assert.Equal(InterviewDrillRatings.NeedsPractice, row.Rating);
            Assert.Equal(dec31, row.UpdatedAt);
            return true;
        });
    }

    [Fact]
    public async Task Got_it_ratings_outside_review_come_back_on_the_ladder_with_glossary_content()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-ladder-glossary");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        const string termId = "ai-llm-mechanics";
        await SeedGlossaryRowAsync(userId, termId, GlossaryTermRatings.GotIt, Base.AddHours(-1));

        var dec24 = new DateTimeOffset(2026, 12, 23, 16, 0, 0, TimeSpan.Zero);
        var notYet = await GetReviewAsync(client);
        Assert.Equal(0, notYet.GetProperty("totalCount").GetInt32());
        Assert.Equal(dec24, notYet.GetProperty("nextReviewAt").GetDateTimeOffset());

        clock.Now = dec24;
        var due = Assert.Single((await GetReviewAsync(client)).GetProperty("items").EnumerateArray());
        Assert.Equal("Rated Got it. Recall it again to keep it fresh.", due.GetProperty("description").GetString());
        Assert.False(string.IsNullOrWhiteSpace(due.GetProperty("glossaryContent").GetProperty("definition").GetString()));

        var gotIt = await ReviewActionAsync(client, token, new { source = "glossary", itemKey = termId, rating = "got-it" });
        Assert.Equal(2, gotIt.GetProperty("step").GetInt32());
        Assert.Equal(new DateTimeOffset(2026, 12, 30, 16, 0, 0, TimeSpan.Zero), gotIt.GetProperty("nextReviewAt").GetDateTimeOffset());
        await WithUserDbAsync(userId, async db =>
        {
            var row = await db.GlossaryTermProgresses.SingleAsync(Ct);
            Assert.Equal(GlossaryTermRatings.GotIt, row.Rating);
            Assert.Equal(Base.AddHours(-1), row.RatedAt);
            return true;
        });
    }

    [Fact]
    public async Task Quiz_outcomes_use_the_ladder_and_new_learners_have_no_review_history()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("review-ladder-quiz");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        Assert.False((await GetReviewAsync(client)).GetProperty("hasReviewHistory").GetBoolean());

        var (_, lessonId) = await SeedWorkspaceAndLessonAsync(userId, Dotnet, "dotnet.async-concurrency", "Lesson A");
        await SeedAttemptAsync(userId, lessonId, Base.AddHours(-1), AnswersJson("q1"));
        var key = $"{lessonId.ToString("D").ToLowerInvariant()}:q1";

        var recalled = await ReviewActionAsync(client, token, new { source = "quiz_miss", itemKey = key, outcome = "recalled" });
        Assert.Equal(1, recalled.GetProperty("step").GetInt32());
        Assert.Equal(new DateTimeOffset(2026, 12, 23, 16, 0, 0, TimeSpan.Zero), recalled.GetProperty("nextReviewAt").GetDateTimeOffset());
        var replay = await ReviewActionAsync(client, token, new { source = "quiz_miss", itemKey = key, outcome = "missed" });
        Assert.Equal(1, replay.GetProperty("step").GetInt32());
        Assert.True((await GetReviewAsync(client)).GetProperty("hasReviewHistory").GetBoolean());
    }

    [Fact]
    public async Task Review_actions_validate_outcomes_and_ratings_per_source()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var (client, token) = await ApiClient.SignedInAsync(host, email: UniqueEmail("review-ladder-validation"));
        const string drillKey = "ai-engineer:ai-rag-retrieval-quality";
        var quizKey = $"{Guid.NewGuid():D}:q1";
        var planKey = Guid.NewGuid().ToString("D");

        await AssertValidationErrorsAsync(
            await PostRawAsync(client, token, JsonSerializer.Serialize(new { source = "drill", itemKey = drillKey, outcome = "done" })),
            ("outcome", "Choose skip, recalled or missed."));
        await AssertValidationErrorsAsync(
            await PostRawAsync(client, token, JsonSerializer.Serialize(new { source = "drill", itemKey = drillKey, outcome = "recalled" })),
            ("outcome", "This review item can't take that outcome."));
        await AssertValidationErrorsAsync(
            await PostRawAsync(client, token, JsonSerializer.Serialize(new { source = "learning_plan", itemKey = planKey, outcome = "skip" })),
            ("outcome", "This review item can't take that outcome."));
        await AssertValidationErrorsAsync(
            await PostRawAsync(client, token, JsonSerializer.Serialize(new { source = "coding_attempt", itemKey = "dotnet-backend-engineer:x", outcome = "missed" })),
            ("outcome", "This review item can't take that outcome."));
        await AssertValidationErrorsAsync(
            await PostRawAsync(client, token, JsonSerializer.Serialize(new { source = "quiz_miss", itemKey = quizKey, rating = "got-it" })),
            ("rating", "Choose a rating for this review item."));
        await AssertValidationErrorsAsync(
            await PostRawAsync(client, token, JsonSerializer.Serialize(new { source = "drill", itemKey = drillKey, rating = "got-it" })),
            ("rating", "Choose a rating for this review item."));
        await AssertValidationErrorsAsync(
            await PostRawAsync(client, token, JsonSerializer.Serialize(new { source = "drill", itemKey = drillKey, rating = "solid", outcome = "skip" })),
            ("rating", "Send a rating or an outcome, not both."));
        await AssertReviewNotFoundAsync(await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/review/complete", token, new { source = "drill", itemKey = drillKey, rating = "solid" }));
        await AssertReviewNotFoundAsync(await ApiClient.SendAsync(
            client, HttpMethod.Post, "/api/v1/review/complete", token, new { source = "drill", itemKey = drillKey, outcome = "skip" }));
    }

    [Theory]
    [InlineData("drill", "/api/v1/interview-drill-progress/ai-engineer/ai-rag-retrieval-quality", "ai-engineer:ai-rag-retrieval-quality", "solid")]
    [InlineData("prep_bank", "/api/v1/prep-bank-progress/ai-engineer/ai-engineer%3Aai.llm-mechanics%3Ajunior%3A1", "ai-engineer:ai.llm-mechanics:junior:1", "got-it")]
    [InlineData("glossary", "/api/v1/glossary-progress/ai-llm-mechanics", "ai-llm-mechanics", "got-it")]
    public async Task Progress_saves_return_the_next_review_date_the_queue_uses(
        string source,
        string path,
        string itemKey,
        string recalled)
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var (client, token) = await ApiClient.SignedInAsync(host, email: UniqueEmail("review-next-date"));

        async Task<DateTimeOffset?> SaveAsync(string? rating)
        {
            var response = await ApiClient.SendAsync(client, HttpMethod.Put, path, token, new { rating, saved = false });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var next = (await ApiClient.ReadJson(response)).GetProperty("nextReviewAt");
            return next.ValueKind == JsonValueKind.Null ? null : next.GetDateTimeOffset();
        }

        // Base is 17:00 on 21 Dec in Manila; the first recall is due at the Manila midnight 3 days on.
        Assert.Equal(new DateTimeOffset(2026, 12, 23, 16, 0, 0, TimeSpan.Zero), await SaveAsync(recalled));
        Assert.Equal(Base, await SaveAsync("needs-practice"));

        var completed = await ReviewActionAsync(client, token, new { source, itemKey, rating = recalled });
        var completionDate = completed.GetProperty("nextReviewAt").GetDateTimeOffset();
        if (source != "drill")
        {
            // Re-saving the same rating keeps its rating time, so the review completion still holds.
            Assert.Equal(completionDate, await SaveAsync(recalled));
        }

        clock.Now = Base.AddHours(1);
        var next = await SaveAsync(source == "drill" ? recalled : "needs-practice");

        Assert.NotNull(next);
        clock.Now = next.Value;
        var due = Assert.Single((await GetReviewAsync(client)).GetProperty("items").EnumerateArray());
        Assert.Equal(next, due.GetProperty("dueAt").GetDateTimeOffset());

        if (source != "drill")
        {
            Assert.Null(await SaveAsync(null));
        }
    }

    [Theory]
    [InlineData("/api/v1/prep-bank-progress/ai-engineer/ai-engineer%3Aai.llm-mechanics%3Ajunior%3A1")]
    [InlineData("/api/v1/glossary-progress/ai-llm-mechanics")]
    public async Task Rating_the_same_again_moves_the_review_date_only_when_flagged_as_rated(string path)
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var (client, token) = await ApiClient.SignedInAsync(host, email: UniqueEmail("review-rated-again"));

        async Task<DateTimeOffset> SaveAsync(object body)
        {
            var response = await ApiClient.SendAsync(client, HttpMethod.Put, path, token, body);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await ApiClient.ReadJson(response)).GetProperty("nextReviewAt").GetDateTimeOffset();
        }

        var first = await SaveAsync(new { rating = "got-it", saved = false, rated = true });

        // A day later, a bookmark or draft save resends the rating and keeps its date.
        clock.Now = Base.AddDays(1);
        Assert.Equal(first, await SaveAsync(new { rating = "got-it", saved = true, answerDraft = "draft" }));
        Assert.Equal(first.AddDays(1), await SaveAsync(new { rating = "got-it", saved = true, rated = true }));
    }

    private static async Task<JsonElement> ReviewActionAsync(HttpClient client, string token, object body)
    {
        var response = await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/review/complete", token, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private WebApplicationFactory<Program> HostWithClockAndDocumentFakes(TimeProvider clock) =>
        factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage())
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddSingleton(clock)));

    private sealed record TableCounts(
        int SkillAssessments,
        int LearningPlanItems,
        int InterviewDrillProgress,
        int PrepBankProgress,
        int StudyWorkspaces,
        int StudyLessons,
        int StudyQuizAttempts,
        int Interviews,
        int AnswerEvaluations,
        int AiUsageLedger,
        int AppSettings);

    private sealed record RecallSnapshot(
        int StudyQuizAttempts,
        int ReviewCompletions,
        int PrepBankProgress,
        int InterviewDrillProgress);

    private async Task<TableCounts> SnapshotCountsAsync(Guid userId) =>
        await WithUserDbAsync(userId, async db => new TableCounts(
            await db.SkillAssessments.CountAsync(Ct),
            await db.LearningPlanItems.CountAsync(Ct),
            await db.InterviewDrillProgress.CountAsync(Ct),
            await db.PrepBankProgress.CountAsync(Ct),
            await db.StudyWorkspaces.CountAsync(Ct),
            await db.StudyLessons.CountAsync(Ct),
            await db.StudyQuizAttempts.CountAsync(Ct),
            await db.Interviews.CountAsync(Ct),
            await db.AnswerEvaluations.CountAsync(Ct),
            await db.AiUsageLedger.CountAsync(Ct),
            await db.AppSettings.CountAsync(Ct)));

    private async Task<RecallSnapshot> SnapshotRecallAsync(Guid userId) =>
        await WithUserDbAsync(userId, async db => new RecallSnapshot(
            await db.StudyQuizAttempts.CountAsync(Ct),
            await db.ReviewCompletions.CountAsync(Ct),
            await db.PrepBankProgress.CountAsync(Ct),
            await db.InterviewDrillProgress.CountAsync(Ct)));

    private static async Task AssertNotFoundAsync(HttpClient client, string token, string source, string itemKey)
    {
        await AssertReviewNotFoundAsync(
            await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                "/api/v1/review/complete",
                token,
                new { source, itemKey }));
    }

    private static async Task AssertReviewNotFoundAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("REVIEW_ITEM_NOT_FOUND", body.GetProperty("code").GetString());
        Assert.Equal("Review item not found.", body.GetProperty("detail").GetString());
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

    private async Task<HttpResponseMessage> PostRawAsync(HttpClient client, string? token, string body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/review/complete")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        if (token is not null)
        {
            request.Headers.Add("X-CSRF-TOKEN", token);
        }

        return await client.SendAsync(request, Ct);
    }

    private static async Task<JsonElement> GetReviewAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/review", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static async Task<JsonElement> CompleteAsync(HttpClient client, string token, string source, string itemKey)
    {
        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/review/complete",
            token,
            new { source, itemKey });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static async Task<JsonElement> GetPlanItemAsync(HttpClient client, string profileKey, Guid itemId)
    {
        var response = await client.GetAsync(
            $"/api/v1/learning-plan?careerProfileKey={Uri.EscapeDataString(profileKey)}",
            Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        return body.GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == itemId)
            .Clone();
    }

    private WebApplicationFactory<Program> HostWithClock(TimeProvider clock, params (string Key, string? Value)[] config) =>
        factory.WithConfig(config).WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton(clock)));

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

    private async Task<Guid> SeedInterviewEvidenceAsync(
        Guid userId,
        string profileKey,
        string competencyKey,
        int evaluationScore,
        DateTimeOffset at)
    {
        var interviewId = Guid.NewGuid();
        await ExecuteUserDbAsync(userId, async db =>
        {
            var (profile, version) = await ProfileAsync(db, profileKey);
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
            var turnId = Guid.NewGuid();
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
                Scores = EvaluationJson(evaluationScore),
                ModelId = "test-reasoning",
                PromptVersion = "answer-eval-5",
                CreatedAt = at,
                UpdatedAt = at,
            });
            await db.SaveChangesAsync(Ct);
        });
        return interviewId;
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

    private static string EvaluationJson(int score) =>
        $$"""{"dimensions":[{"key":"technical_accuracy","displayName":"Technical Accuracy","score":{{score}},"assessed":true,"evidence":"Evidence."}],"strengths":[],"weaknesses":[],"improvedAnswer":""}""";

    private async Task<(Guid WorkspaceId, Guid LessonId)> SeedWorkspaceAndLessonAsync(
        Guid userId,
        string? profileKey,
        string? competencyKey,
        string title,
        string quizJson = DefaultQuizJson,
        string explainBackJson = "[]")
    {
        var workspaceId = Guid.NewGuid();
        var lessonId = Guid.NewGuid();
        await ExecuteUserDbAsync(userId, async db =>
        {
            Guid? profileId = null;
            if (profileKey is not null)
            {
                profileId = await db.CareerProfiles
                    .Where(profile => profile.ProfileKey == profileKey)
                    .Select(profile => (Guid?)profile.Id)
                    .FirstOrDefaultAsync(Ct);
            }

            db.StudyWorkspaces.Add(new StudyWorkspace
            {
                Id = workspaceId,
                Topic = "Topic",
                CareerProfileId = profileId,
                CompetencyKey = competencyKey,
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            db.StudyLessons.Add(new StudyLesson
            {
                Id = lessonId,
                StudyWorkspaceId = workspaceId,
                LessonNumber = 1,
                Title = title,
                Quiz = quizJson,
                ExplainBack = explainBackJson,
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            await db.SaveChangesAsync(Ct);
        });
        return (workspaceId, lessonId);
    }

    private async Task SeedExplainBackAttemptAsync(
        Guid userId,
        Guid lessonId,
        string promptId,
        int checkedCount,
        int keyPointCount,
        DateTimeOffset createdAt)
    {
        await ExecuteUserDbAsync(userId, async db =>
        {
            db.StudyExplainBackAttempts.Add(new StudyExplainBackAttempt
            {
                Id = Guid.NewGuid(),
                StudyLessonId = lessonId,
                PromptId = promptId,
                Explanation = "Explanation",
                CheckedKeyPoints = "[]",
                CheckedCount = checkedCount,
                KeyPointCount = keyPointCount,
                CreatedAt = createdAt,
            });
            await db.SaveChangesAsync(Ct);
        });
    }

    private async Task SeedAttemptAsync(
        Guid userId,
        Guid lessonId,
        DateTimeOffset createdAt,
        string answersJson,
        int totalCount = 4,
        int correctCount = 0)
    {
        await ExecuteUserDbAsync(userId, async db =>
        {
            db.StudyQuizAttempts.Add(new StudyQuizAttempt
            {
                Id = Guid.NewGuid(),
                StudyLessonId = lessonId,
                Answers = answersJson,
                CorrectCount = correctCount,
                TotalCount = totalCount,
                CreatedAt = createdAt,
            });
            await db.SaveChangesAsync(Ct);
        });
    }

    private static string AnswersJson(params string[] missedQuestionIds)
    {
        var missed = missedQuestionIds.ToHashSet(StringComparer.Ordinal);
        var results = new List<object>();
        foreach (var questionId in new[] { "q1", "q2", "q3", "q4" })
        {
            results.Add(new
            {
                questionId,
                selectedOptionIndex = missed.Contains(questionId) ? 1 : 0,
                correctOptionIndex = 0,
                correct = !missed.Contains(questionId),
                explanation = "Explanation",
            });
        }

        foreach (var extra in missedQuestionIds.Where(id => id is not ("q1" or "q2" or "q3" or "q4")))
        {
            results.Add(new
            {
                questionId = extra,
                selectedOptionIndex = 1,
                correctOptionIndex = 0,
                correct = false,
                explanation = "Explanation",
            });
        }

        return JsonSerializer.Serialize(results);
    }

    private static async Task<(
        string Question,
        string CompetencyDisplayName,
        int ProfileVersion,
        string ModelAnswer,
        string RubricSignal,
        (string Title, string Publisher, string Url) Source)> PrepBankItemAsync(
        HttpClient client,
        string profileKey,
        string itemId)
    {
        var response = await client.GetAsync($"/api/v1/interview-prep/{profileKey}", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        var item = body.GetProperty("items").EnumerateArray()
            .Single(row => row.GetProperty("id").GetString() == itemId);
        var source = item.GetProperty("source");
        return (
            item.GetProperty("question").GetString()!,
            item.GetProperty("competencyDisplayName").GetString()!,
            body.GetProperty("profileVersion").GetInt32(),
            item.GetProperty("modelAnswer").GetString()!,
            item.GetProperty("rubricSignal").GetString()!,
            (
                source.GetProperty("title").GetString()!,
                source.GetProperty("publisher").GetString()!,
                source.GetProperty("url").GetString()!
            ));
    }

    private async Task SeedPrepBankRowAsync(
        Guid userId,
        string profileKey,
        string questionId,
        string competencyKey,
        string? rating,
        DateTimeOffset? ratedAt,
        bool saved = false,
        string? draft = null)
    {
        await ExecuteUserDbAsync(userId, async db =>
        {
            db.PrepBankProgress.Add(new PrepBankProgress
            {
                Id = Guid.NewGuid(),
                ProfileKey = profileKey,
                ProfileVersion = 1,
                QuestionId = questionId,
                CompetencyKey = competencyKey,
                Rating = rating,
                AnswerDraft = draft,
                Saved = saved,
                RatedAt = ratedAt,
                CreatedAt = ratedAt ?? Base,
                UpdatedAt = ratedAt ?? Base,
            });
            await db.SaveChangesAsync(Ct);
        });
    }

    private async Task SeedGlossaryRowAsync(
        Guid userId,
        string termId,
        string? rating,
        DateTimeOffset? ratedAt,
        bool saved = false)
    {
        await ExecuteUserDbAsync(userId, async db =>
        {
            db.GlossaryTermProgresses.Add(new GlossaryTermProgress
            {
                Id = Guid.NewGuid(),
                TermId = termId,
                Rating = rating,
                RatedAt = ratedAt,
                Saved = saved,
                CreatedAt = ratedAt ?? Base,
                UpdatedAt = ratedAt ?? Base,
            });
            await db.SaveChangesAsync(Ct);
        });
    }

    private static async Task<string> GlossaryTermAsync(HttpClient client, string termId)
    {
        var response = await client.GetAsync("/api/v1/glossary", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        return body.EnumerateArray()
            .Single(entry => entry.GetProperty("id").GetString() == termId)
            .GetProperty("term")
            .GetString()!;
    }

    private async Task SeedPrepBankCompletionAsync(
        Guid userId,
        string itemKey,
        DateTimeOffset completedAt,
        DateTimeOffset nextReviewAt)
    {
        await ExecuteUserDbAsync(userId, async db =>
        {
            db.ReviewCompletions.Add(new ReviewCompletion
            {
                Id = Guid.NewGuid(),
                Source = ReviewQueueRules.SourcePrepBank,
                ItemKey = itemKey,
                CompletedAt = completedAt,
                NextReviewAt = nextReviewAt,
            });
            await db.SaveChangesAsync(Ct);
        });
    }

    private async Task SeedDrillRowAsync(
        Guid userId,
        string profileKey,
        string drillId,
        string competencyKey,
        string rating,
        DateTimeOffset updatedAt)
    {
        await ExecuteUserDbAsync(userId, async db =>
        {
            db.InterviewDrillProgress.Add(new InterviewDrillProgress
            {
                Id = Guid.NewGuid(),
                ProfileKey = profileKey,
                DrillId = drillId,
                CompetencyKey = competencyKey,
                Rating = rating,
                CreatedAt = updatedAt,
                UpdatedAt = updatedAt,
            });
            await db.SaveChangesAsync(Ct);
        });
    }

    private async Task SeedCodingAttemptAsync(
        Guid userId,
        string challengeKey,
        string status,
        int passed,
        int total,
        DateTimeOffset createdAt)
    {
        var profileKey = CodingChallengeCatalog.Find(challengeKey)?.Challenge.CareerProfileKey
            ?? "dotnet-backend-engineer";
        await ExecuteUserDbAsync(userId, async db =>
        {
            db.CodingAttempts.Add(new CodingAttempt
            {
                Id = Guid.NewGuid(),
                ChallengeKey = challengeKey,
                Language = "csharp",
                CareerProfileKey = profileKey,
                Code = "code",
                Status = status,
                PassedTests = passed,
                TotalTests = total,
                Result = $$"""{"status":"{{status}}","passedTests":{{passed}},"totalTests":{{total}},"tests":[],"compileError":null,"runtimeError":null,"timedOut":false}""",
                CreatedAt = createdAt,
            });
            await db.SaveChangesAsync(Ct);
        });
    }

    private async Task<(Guid InterviewId, Guid TurnId, Guid CareerProfileId, Guid CareerProfileVersionId)> SeedEndedInterviewAsync(
        Guid userId,
        string profileKey)
    {
        var interviewId = Guid.NewGuid();
        var turnId = Guid.NewGuid();
        Guid profileId = Guid.Empty;
        Guid versionId = Guid.Empty;
        await ExecuteUserDbAsync(userId, async db =>
        {
            var (profile, version) = await ProfileAsync(db, profileKey);
            profileId = profile.Id;
            versionId = version.Id;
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
                EndedAt = Base,
                LastCheckpointAt = Base,
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            db.InterviewTurns.Add(new InterviewTurn
            {
                Id = turnId,
                InterviewId = interviewId,
                Sequence = 1,
                Question = "Question?",
                Answer = "Answer.",
                CompetencyKey = "dotnet.async-concurrency",
                QuestionType = "concept",
                CreatedAt = Base,
                AnsweredAt = Base,
            });
            await db.SaveChangesAsync(Ct);
        });
        return (interviewId, turnId, profileId, versionId);
    }

    private async Task SeedPracticeDrillAsync(
        Guid userId,
        Guid sourceInterviewId,
        Guid sourceTurnId,
        Guid careerProfileId,
        Guid careerProfileVersionId,
        string question,
        string competencyKey,
        string status,
        string? evaluationJson,
        DateTimeOffset? evaluatedAt)
    {
        await ExecuteUserDbAsync(userId, async db =>
        {
            db.PracticeDrills.Add(new PracticeDrill
            {
                Id = Guid.NewGuid(),
                SourceInterviewId = sourceInterviewId,
                SourceTurnId = sourceTurnId,
                CareerProfileId = careerProfileId,
                CareerProfileVersionId = careerProfileVersionId,
                Question = question,
                CompetencyKey = competencyKey,
                QuestionType = "concept",
                TargetLevel = "mid",
                JudgedLevel = "mid",
                Status = status,
                Evaluation = evaluationJson,
                EvaluatedAt = evaluatedAt,
                CreatedAt = evaluatedAt ?? Base,
                UpdatedAt = evaluatedAt ?? Base,
            });
            await db.SaveChangesAsync(Ct);
        });
    }

    private static string WeakDrillEvaluationJson(params (int? Score, bool Assessed)[] dimensions)
    {
        var entries = dimensions.Select(dimension =>
        {
            var score = dimension.Score is { } value
                ? value.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : "null";
            var assessed = dimension.Assessed ? "true" : "false";
            return $$"""{"key":"k","displayName":"K","score":{{score}},"assessed":{{assessed}},"evidence":""}""";
        });
        return $$"""{"dimensions":[{{string.Join(",", entries)}}],"strengths":[],"weaknesses":[],"improvedAnswer":""}""";
    }
}
