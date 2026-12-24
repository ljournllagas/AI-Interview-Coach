using System.Globalization;
using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.Coding;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.PrepBriefs;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Drills;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.Progress;

[Collection("api-progress")]
public sealed class WeakEvidenceReviewTests(ApiFactory factory) : IAsyncLifetime
{
    private const string CodingKey = "dotnet-backend-engineer:distinct-in-order";

    private static readonly DateTimeOffset Base = new(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await CleanupAsync(db);
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = factory.CreateDbContext();
        await CleanupAsync(db);
    }

    [Fact]
    public async Task Coding_failing_latest_attempt_is_due_with_fields()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-coding-fields");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        await SeedCodingAttemptAsync(userId, "distinct-in-order", "failed", 2, 5, Base);

        var queue = await GetReviewAsync(client);
        Assert.Equal(1, queue.GetProperty("totalCount").GetInt32());
        var counts = queue.GetProperty("counts");
        Assert.Equal(1, counts.GetProperty("codingAttempt").GetInt32());
        Assert.Equal(0, counts.GetProperty("practiceDrill").GetInt32());
        Assert.Equal(1, counts.GetProperty("total").GetInt32());
        var item = Assert.Single(queue.GetProperty("items").EnumerateArray());
        Assert.Equal("coding_attempt", item.GetProperty("source").GetString());
        Assert.Equal(CodingKey, item.GetProperty("itemKey").GetString());
        Assert.Equal("dotnet-backend-engineer", item.GetProperty("profileKey").GetString());
        Assert.Equal(".NET Backend Engineer", item.GetProperty("profileDisplayName").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("competencyKey").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("competencyDisplayName").ValueKind);
        Assert.Equal("Distinct values in order", item.GetProperty("title").GetString());
        Assert.Equal("Latest attempt passed 2 of 5 tests.", item.GetProperty("description").GetString());
        Assert.Equal(Base, item.GetProperty("dueAt").GetDateTimeOffset());
        Assert.Equal("distinct-in-order", item.GetProperty("codingChallengeKey").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("drillId").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("practiceDrillId").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("practiceDrillSourceInterviewId").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("practiceDrillSourceJobDescriptionId").ValueKind);
    }

    [Fact]
    public async Task Coding_zero_total_tests_description()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-coding-zero");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        await SeedCodingAttemptAsync(userId, "distinct-in-order", "compile_error", 0, 0, Base);

        var queue = await GetReviewAsync(client);
        var item = Assert.Single(queue.GetProperty("items").EnumerateArray());
        Assert.Equal("Latest attempt did not run its tests.", item.GetProperty("description").GetString());
    }

    [Fact]
    public async Task Coding_each_non_passed_status_is_due()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-coding-statuses");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        await SeedCodingAttemptAsync(userId, "distinct-in-order", "failed", 2, 5, Base);
        await SeedCodingAttemptAsync(userId, "top-k-tokens", "runtime_error", 3, 4, Base);
        await SeedCodingAttemptAsync(userId, "merge-intervals", "timeout", 1, 3, Base);
        await SeedCodingAttemptAsync(userId, "chunk-by-size", "compile_error", 0, 0, Base.AddMinutes(-5));

        var queue = await GetReviewAsync(client);
        Assert.Equal(4, queue.GetProperty("totalCount").GetInt32());
        var items = queue.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(4, items.Count);
        Assert.All(items, item => Assert.Equal("coding_attempt", item.GetProperty("source").GetString()));
        Assert.Equal(
            [
                "dotnet-backend-engineer:chunk-by-size",
                "ai-engineer:merge-intervals",
                "ai-engineer:top-k-tokens",
                "dotnet-backend-engineer:distinct-in-order",
            ],
            items.Select(item => item.GetProperty("itemKey").GetString()!).ToList());
        Assert.Equal(
            [Base.AddMinutes(-5), Base, Base, Base],
            items.Select(item => item.GetProperty("dueAt").GetDateTimeOffset()).ToList());
    }

    [Fact]
    public async Task Coding_later_pass_clears_item()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-coding-pass");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        await SeedCodingAttemptAsync(userId, "distinct-in-order", "failed", 2, 5, Base);
        await SeedCodingAttemptAsync(userId, "distinct-in-order", "passed", 4, 4, Base.AddMinutes(1));
        await SeedCodingAttemptAsync(userId, "retry-delays", "passed", 4, 4, Base);
        await SeedCodingAttemptAsync(userId, "retry-delays", "failed", 3, 4, Base.AddMinutes(1));

        var queue = await GetReviewAsync(client);
        var item = Assert.Single(queue.GetProperty("items").EnumerateArray());
        Assert.Equal("dotnet-backend-engineer:retry-delays", item.GetProperty("itemKey").GetString());
        Assert.Equal("retry-delays", item.GetProperty("codingChallengeKey").GetString());
        Assert.Equal("Latest attempt passed 3 of 4 tests.", item.GetProperty("description").GetString());
    }

    [Fact]
    public async Task Coding_stale_challenge_and_profile_mismatch_are_skipped()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-coding-stale");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        await SeedCodingAttemptAsync(
            userId,
            "removed-challenge",
            "failed",
            1,
            2,
            Base,
            profileKey: "dotnet-backend-engineer");
        await SeedCodingAttemptAsync(
            userId,
            "distinct-in-order",
            "failed",
            1,
            5,
            Base,
            profileKey: "other");

        var queue = await GetReviewAsync(client);
        Assert.Equal(0, queue.GetProperty("totalCount").GetInt32());
        Assert.Empty(queue.GetProperty("items").EnumerateArray());
        Assert.Equal(0, queue.GetProperty("counts").GetProperty("codingAttempt").GetInt32());
    }

    [Fact]
    public async Task Coding_completion_suppresses_for_two_days_and_new_failure_redue()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-coding-suppress");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        await SeedCodingAttemptAsync(userId, "distinct-in-order", "failed", 2, 5, Base);

        var first = await CompleteAsync(client, token, "coding_attempt", CodingKey);
        Assert.Equal("coding_attempt", first.GetProperty("source").GetString());
        Assert.Equal(CodingKey, first.GetProperty("itemKey").GetString());
        Assert.Equal(Base, first.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(
            Base + ReviewQueueRules.WeakReviewInterval,
            first.GetProperty("nextReviewAt").GetDateTimeOffset());

        clock.Now = Base.AddHours(1);
        var second = await CompleteAsync(client, token, "coding_attempt", CodingKey);
        Assert.Equal(Base, second.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(
            Base + ReviewQueueRules.WeakReviewInterval,
            second.GetProperty("nextReviewAt").GetDateTimeOffset());

        clock.Now = Base.AddDays(1);
        var hidden = await GetReviewAsync(client);
        Assert.Equal(0, hidden.GetProperty("totalCount").GetInt32());
        Assert.Empty(hidden.GetProperty("items").EnumerateArray());

        clock.Now = Base + ReviewQueueRules.WeakReviewInterval;
        var dueAgain = await GetReviewAsync(client);
        Assert.Equal(1, dueAgain.GetProperty("totalCount").GetInt32());
        Assert.Single(dueAgain.GetProperty("items").EnumerateArray());

        var third = await CompleteAsync(client, token, "coding_attempt", CodingKey);
        Assert.Equal(Base.AddDays(2), third.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(Base.AddDays(4), third.GetProperty("nextReviewAt").GetDateTimeOffset());

        clock.Now = Base.AddDays(2).AddMinutes(1);
        await SeedCodingAttemptAsync(userId, "distinct-in-order", "failed", 3, 5, clock.Now);

        var afterNewFailure = await GetReviewAsync(client);
        var item = Assert.Single(afterNewFailure.GetProperty("items").EnumerateArray());
        Assert.Equal(clock.Now, item.GetProperty("dueAt").GetDateTimeOffset());
        Assert.Equal("Latest attempt passed 3 of 5 tests.", item.GetProperty("description").GetString());
    }

    [Fact]
    public async Task Coding_completion_404s_and_400()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var emailA = UniqueEmail("weak-coding-complete-a");
        var emailB = UniqueEmail("weak-coding-complete-b");
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: emailA);
        await ApiClient.SignedInAsync(host, email: emailB);
        var userIdA = await UserIdAsync(emailA);
        var userIdB = await UserIdAsync(emailB);
        await SeedCodingAttemptAsync(userIdA, "distinct-in-order", "passed", 4, 4, Base);
        await SeedCodingAttemptAsync(
            userIdA,
            "retry-delays",
            "failed",
            1,
            4,
            Base,
            profileKey: "ai-engineer");
        await SeedCodingAttemptAsync(userIdB, "merge-intervals", "failed", 1, 4, Base);

        var invalid = await ApiClient.SendAsync(
            clientA,
            HttpMethod.Post,
            "/api/v1/review/complete",
            tokenA,
            new { source = "coding_attempt", itemKey = "dotnet" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var invalidBody = await ApiClient.ReadJson(invalid);
        Assert.Equal(
            "Choose a review item.",
            invalidBody.GetProperty("errors").GetProperty("itemKey").EnumerateArray().Single().GetString());

        await AssertNotFoundAsync(clientA, tokenA, "coding_attempt", "dotnet-backend-engineer:removed-challenge");
        await AssertNotFoundAsync(clientA, tokenA, "coding_attempt", "ai-engineer:retry-delays");
        await AssertNotFoundAsync(clientA, tokenA, "coding_attempt", "dotnet-backend-engineer:chunk-by-size");
        await AssertNotFoundAsync(clientA, tokenA, "coding_attempt", CodingKey);
        await AssertNotFoundAsync(clientA, tokenA, "coding_attempt", "ai-engineer:merge-intervals");
    }

    [Fact]
    public async Task Coding_completion_does_not_change_attempts()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-coding-snapshot");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        await SeedCodingAttemptAsync(userId, "distinct-in-order", "failed", 2, 5, Base);

        var before = await WithUserDbAsync(userId, async db =>
            await db.CodingAttempts
                .AsNoTracking()
                .OrderBy(row => row.Id)
                .Select(row => new CodingAttemptSnapshot(
                    row.UserId,
                    row.Id,
                    row.ChallengeKey,
                    row.Language,
                    row.CareerProfileKey,
                    row.Code,
                    row.Status,
                    row.PassedTests,
                    row.TotalTests,
                    row.Result,
                    row.Feedback,
                    row.FeedbackPromptVersion,
                    row.FeedbackModelId,
                    row.FeedbackAt,
                    row.CreatedAt))
                .ToListAsync(Ct));

        await CompleteAsync(client, token, "coding_attempt", CodingKey);

        var after = await WithUserDbAsync(userId, async db =>
            await db.CodingAttempts
                .AsNoTracking()
                .OrderBy(row => row.Id)
                .Select(row => new CodingAttemptSnapshot(
                    row.UserId,
                    row.Id,
                    row.ChallengeKey,
                    row.Language,
                    row.CareerProfileKey,
                    row.Code,
                    row.Status,
                    row.PassedTests,
                    row.TotalTests,
                    row.Result,
                    row.Feedback,
                    row.FeedbackPromptVersion,
                    row.FeedbackModelId,
                    row.FeedbackAt,
                    row.CreatedAt))
                .ToListAsync(Ct));

        Assert.Equal(before, after);
        Assert.Single(before);
        await WithUserDbAsync(userId, async db =>
        {
            var completion = await db.ReviewCompletions.SingleAsync(Ct);
            Assert.Equal("coding_attempt", completion.Source);
            Assert.Equal(CodingKey, completion.ItemKey);
            return true;
        });
    }

    [Fact]
    public async Task Coding_other_user_attempts_never_appear()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var emailA = UniqueEmail("weak-coding-other-a");
        var emailB = UniqueEmail("weak-coding-other-b");
        var (clientA, _) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, _) = await ApiClient.SignedInAsync(host, email: emailB);
        var userIdA = await UserIdAsync(emailA);
        var userIdB = await UserIdAsync(emailB);
        await SeedCodingAttemptAsync(userIdA, "chunk-by-size", "failed", 1, 4, Base);
        await SeedCodingAttemptAsync(userIdB, "distinct-in-order", "failed", 2, 5, Base);

        var queueA = await GetReviewAsync(clientA);
        var itemA = Assert.Single(queueA.GetProperty("items").EnumerateArray());
        Assert.Equal("dotnet-backend-engineer:chunk-by-size", itemA.GetProperty("itemKey").GetString());

        var queueB = await GetReviewAsync(clientB);
        var itemB = Assert.Single(queueB.GetProperty("items").EnumerateArray());
        Assert.Equal(CodingKey, itemB.GetProperty("itemKey").GetString());
    }

    [Fact]
    public async Task Practice_weak_latest_drill_is_due_with_fields()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-practice-fields");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var source = await SeedEndedInterviewAsync(userId, "dotnet-backend-engineer");
        var drillId = await SeedPracticeDrillAsync(
            userId,
            source.InterviewId,
            source.TurnId,
            null,
            null,
            source.CareerProfileId,
            source.CareerProfileVersionId,
            "  How do you prevent deadlocks?  ",
            "dotnet.async-concurrency",
            PracticeDrillStatuses.Evaluated,
            EvaluationJson((6, true), (7, true)),
            Base);

        var queue = await GetReviewAsync(client);
        Assert.Equal(1, queue.GetProperty("totalCount").GetInt32());
        var counts = queue.GetProperty("counts");
        Assert.Equal(0, counts.GetProperty("codingAttempt").GetInt32());
        Assert.Equal(1, counts.GetProperty("practiceDrill").GetInt32());
        Assert.Equal(1, counts.GetProperty("total").GetInt32());
        var item = Assert.Single(queue.GetProperty("items").EnumerateArray());
        Assert.Equal("practice_drill", item.GetProperty("source").GetString());
        Assert.Equal(drillId.ToString("D").ToLowerInvariant(), item.GetProperty("itemKey").GetString());
        Assert.Equal(drillId, item.GetProperty("practiceDrillId").GetGuid());
        Assert.Equal(source.InterviewId, item.GetProperty("practiceDrillSourceInterviewId").GetGuid());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("practiceDrillSourceJobDescriptionId").ValueKind);
        Assert.Equal("dotnet-backend-engineer", item.GetProperty("profileKey").GetString());
        Assert.Equal(".NET Backend Engineer", item.GetProperty("profileDisplayName").GetString());
        Assert.Equal("dotnet.async-concurrency", item.GetProperty("competencyKey").GetString());
        Assert.Equal("Async and concurrency", item.GetProperty("competencyDisplayName").GetString());
        Assert.Equal("How do you prevent deadlocks?", item.GetProperty("title").GetString());
        Assert.Equal("Scored below target in your latest practice drill.", item.GetProperty("description").GetString());
        Assert.Equal(Base, item.GetProperty("dueAt").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("codingChallengeKey").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("drillId").ValueKind);
    }

    [Fact]
    public async Task Practice_mean_exactly_seven_is_not_due()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-practice-seven");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var source = await SeedEndedInterviewAsync(userId, "dotnet-backend-engineer");
        await SeedPracticeDrillAsync(
            userId,
            source.InterviewId,
            source.TurnId,
            null,
            null,
            source.CareerProfileId,
            source.CareerProfileVersionId,
            "Question?",
            "dotnet.async-concurrency",
            PracticeDrillStatuses.Evaluated,
            EvaluationJson((7, true), (7, true)),
            Base);

        var queue = await GetReviewAsync(client);
        Assert.Equal(0, queue.GetProperty("totalCount").GetInt32());
        Assert.Empty(queue.GetProperty("items").EnumerateArray());
        Assert.Equal(0, queue.GetProperty("counts").GetProperty("practiceDrill").GetInt32());
    }

    [Fact]
    public async Task Practice_malformed_evaluations_are_skipped()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-practice-malformed");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var malformed = new string?[]
        {
            null,
            "null",
            "{}",
            "[]",
            "\"text\"",
            """{"dimensions":null}""",
            """{"dimensions":"x"}""",
            """{"dimensions":[{"assessed":null}]}""",
            """{"dimensions":[{"key":"k","displayName":"K","score":8,"assessed":false,"evidence":""}]}""",
        };
        foreach (var evaluationJson in malformed)
        {
            var source = await SeedEndedInterviewAsync(userId, "dotnet-backend-engineer");
            await SeedPracticeDrillAsync(
                userId,
                source.InterviewId,
                source.TurnId,
                null,
                null,
                source.CareerProfileId,
                source.CareerProfileVersionId,
                "Malformed?",
                "dotnet.async-concurrency",
                PracticeDrillStatuses.Evaluated,
                evaluationJson,
                Base);
        }

        var skipped = await GetReviewAsync(client);
        Assert.Equal(0, skipped.GetProperty("totalCount").GetInt32());
        Assert.Empty(skipped.GetProperty("items").EnumerateArray());

        var validSource = await SeedEndedInterviewAsync(userId, "dotnet-backend-engineer");
        var validDrillId = await SeedPracticeDrillAsync(
            userId,
            validSource.InterviewId,
            validSource.TurnId,
            null,
            null,
            validSource.CareerProfileId,
            validSource.CareerProfileVersionId,
            "Valid?",
            "dotnet.async-concurrency",
            PracticeDrillStatuses.Evaluated,
            """{"dimensions":[null,{"key":"k","displayName":"K","score":3,"assessed":true,"evidence":""}],"strengths":[],"weaknesses":[],"improvedAnswer":""}""",
            Base);

        var queue = await GetReviewAsync(client);
        Assert.Equal(1, queue.GetProperty("totalCount").GetInt32());
        var item = Assert.Single(queue.GetProperty("items").EnumerateArray());
        Assert.Equal(validDrillId.ToString("D").ToLowerInvariant(), item.GetProperty("itemKey").GetString());
    }

    [Fact]
    public async Task Practice_ready_and_answered_drills_are_ignored()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-practice-ignored");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var readySource = await SeedEndedInterviewAsync(userId, "dotnet-backend-engineer");
        await SeedPracticeDrillAsync(
            userId,
            readySource.InterviewId,
            readySource.TurnId,
            null,
            null,
            readySource.CareerProfileId,
            readySource.CareerProfileVersionId,
            "Ready?",
            "dotnet.async-concurrency",
            PracticeDrillStatuses.Ready,
            EvaluationJson((4, true), (4, true)),
            Base);
        var answeredSource = await SeedEndedInterviewAsync(userId, "dotnet-backend-engineer");
        await SeedPracticeDrillAsync(
            userId,
            answeredSource.InterviewId,
            answeredSource.TurnId,
            null,
            null,
            answeredSource.CareerProfileId,
            answeredSource.CareerProfileVersionId,
            "Answered?",
            "dotnet.async-concurrency",
            PracticeDrillStatuses.Answered,
            EvaluationJson((4, true), (4, true)),
            Base);

        var queue = await GetReviewAsync(client);
        Assert.Equal(0, queue.GetProperty("totalCount").GetInt32());
        Assert.Empty(queue.GetProperty("items").EnumerateArray());
        Assert.Equal(0, queue.GetProperty("counts").GetProperty("practiceDrill").GetInt32());
    }

    [Fact]
    public async Task Practice_newer_strong_drill_clears_and_newer_weak_drill_replaces()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-practice-replace");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var source = await SeedEndedInterviewAsync(userId, "dotnet-backend-engineer");
        await SeedPracticeDrillAsync(
            userId,
            source.InterviewId,
            source.TurnId,
            null,
            null,
            source.CareerProfileId,
            source.CareerProfileVersionId,
            "Question?",
            "dotnet.async-concurrency",
            PracticeDrillStatuses.Evaluated,
            EvaluationJson((6, true), (7, true)),
            Base);
        await SeedPracticeDrillAsync(
            userId,
            source.InterviewId,
            source.TurnId,
            null,
            null,
            source.CareerProfileId,
            source.CareerProfileVersionId,
            "Question?",
            "dotnet.async-concurrency",
            PracticeDrillStatuses.Evaluated,
            EvaluationJson((8, true), (8, true)),
            Base.AddHours(1));

        var cleared = await GetReviewAsync(client);
        Assert.Equal(0, cleared.GetProperty("totalCount").GetInt32());
        Assert.Empty(cleared.GetProperty("items").EnumerateArray());

        var newestId = await SeedPracticeDrillAsync(
            userId,
            source.InterviewId,
            source.TurnId,
            null,
            null,
            source.CareerProfileId,
            source.CareerProfileVersionId,
            "Question?",
            "dotnet.async-concurrency",
            PracticeDrillStatuses.Evaluated,
            EvaluationJson((5, true), (6, true)),
            Base.AddHours(2));

        var replaced = await GetReviewAsync(client);
        Assert.Equal(1, replaced.GetProperty("totalCount").GetInt32());
        var item = Assert.Single(replaced.GetProperty("items").EnumerateArray());
        Assert.Equal(newestId.ToString("D").ToLowerInvariant(), item.GetProperty("itemKey").GetString());
        Assert.Equal(newestId, item.GetProperty("practiceDrillId").GetGuid());
        Assert.Equal(Base.AddHours(2), item.GetProperty("dueAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Practice_same_evaluated_at_orders_by_drill_id_ordinal()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-practice-order");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var seededIds = new[]
        {
            Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff"),
            Guid.Parse("00000000-0000-0000-0000-000000000004"),
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
        };
        foreach (var drillId in seededIds)
        {
            var source = await SeedEndedInterviewAsync(userId, "dotnet-backend-engineer");
            var seededId = await SeedPracticeDrillAsync(
                userId,
                source.InterviewId,
                source.TurnId,
                null,
                null,
                source.CareerProfileId,
                source.CareerProfileVersionId,
                "Question?",
                "dotnet.async-concurrency",
                PracticeDrillStatuses.Evaluated,
                EvaluationJson((6, true), (7, true)),
                Base,
                drillId: drillId);
            Assert.Equal(drillId, seededId);
        }

        var queue = await GetReviewAsync(client);
        Assert.Equal(4, queue.GetProperty("totalCount").GetInt32());
        var items = queue.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(
            [
                "00000000-0000-0000-0000-000000000004",
                "11111111-1111-1111-1111-111111111111",
                "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
                "ffffffff-ffff-ffff-ffff-ffffffffffff",
            ],
            items.Select(item => item.GetProperty("itemKey").GetString()!).ToList());
        Assert.All(items, item => Assert.Equal(Base, item.GetProperty("dueAt").GetDateTimeOffset()));
    }

    [Fact]
    public async Task Practice_prep_brief_drills_group_by_question_and_link_job_description()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-practice-prep-brief");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var brief = await SeedPrepBriefAsync(userId);
        var olderQuestionZeroId = await SeedPracticeDrillAsync(
            userId,
            null,
            null,
            brief.PrepBriefId,
            0,
            brief.CareerProfileId,
            brief.CareerProfileVersionId,
            "  Question zero?  ",
            "prep-brief",
            PracticeDrillStatuses.Evaluated,
            EvaluationJson((6, true), (6, true)),
            Base);
        var newestQuestionZeroId = await SeedPracticeDrillAsync(
            userId,
            null,
            null,
            brief.PrepBriefId,
            0,
            brief.CareerProfileId,
            brief.CareerProfileVersionId,
            "  Question zero?  ",
            "prep-brief",
            PracticeDrillStatuses.Evaluated,
            EvaluationJson((6, true), (7, true)),
            Base.AddHours(1));
        var questionOneId = await SeedPracticeDrillAsync(
            userId,
            null,
            null,
            brief.PrepBriefId,
            1,
            brief.CareerProfileId,
            brief.CareerProfileVersionId,
            "  Question one?  ",
            "prep-brief",
            PracticeDrillStatuses.Evaluated,
            EvaluationJson((5, true), (7, true)),
            Base);
        var secondBrief = await SeedPrepBriefAsync(userId);
        var olderSecondBriefId = await SeedPracticeDrillAsync(
            userId,
            null,
            null,
            secondBrief.PrepBriefId,
            0,
            secondBrief.CareerProfileId,
            secondBrief.CareerProfileVersionId,
            "  Second brief question?  ",
            "prep-brief",
            PracticeDrillStatuses.Evaluated,
            EvaluationJson((6, true), (6, true)),
            Base);
        var newestSecondBriefId = await SeedPracticeDrillAsync(
            userId,
            null,
            null,
            secondBrief.PrepBriefId,
            0,
            secondBrief.CareerProfileId,
            secondBrief.CareerProfileVersionId,
            "  Second brief question?  ",
            "prep-brief",
            PracticeDrillStatuses.Evaluated,
            EvaluationJson((5, true), (6, true)),
            Base.AddHours(2));

        var queue = await GetReviewAsync(client);
        Assert.Equal(3, queue.GetProperty("totalCount").GetInt32());
        var counts = queue.GetProperty("counts");
        Assert.Equal(3, counts.GetProperty("practiceDrill").GetInt32());
        Assert.Equal(3, counts.GetProperty("total").GetInt32());
        var items = queue.GetProperty("items").EnumerateArray().ToList();
        var itemKeys = items.Select(item => item.GetProperty("itemKey").GetString()!).ToList();
        Assert.Equal(
            [
                questionOneId.ToString("D").ToLowerInvariant(),
                newestQuestionZeroId.ToString("D").ToLowerInvariant(),
                newestSecondBriefId.ToString("D").ToLowerInvariant(),
            ],
            itemKeys);
        Assert.DoesNotContain(olderQuestionZeroId.ToString("D").ToLowerInvariant(), itemKeys);
        Assert.DoesNotContain(olderSecondBriefId.ToString("D").ToLowerInvariant(), itemKeys);
        Assert.Equal(
            ["Question one?", "Question zero?", "Second brief question?"],
            items.Select(item => item.GetProperty("title").GetString()!).ToList());
        Assert.Equal(
            [Base, Base.AddHours(1), Base.AddHours(2)],
            items.Select(item => item.GetProperty("dueAt").GetDateTimeOffset()).ToList());
        var expectedJobDescriptionIds = new[]
        {
            brief.JobDescriptionId,
            brief.JobDescriptionId,
            secondBrief.JobDescriptionId,
        };
        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            Assert.Equal(
                expectedJobDescriptionIds[index],
                item.GetProperty("practiceDrillSourceJobDescriptionId").GetGuid());
            Assert.Equal(JsonValueKind.Null, item.GetProperty("practiceDrillSourceInterviewId").ValueKind);
            Assert.Equal(JsonValueKind.Null, item.GetProperty("competencyKey").ValueKind);
            Assert.Equal("Prep brief question", item.GetProperty("competencyDisplayName").GetString());
            Assert.Equal("dotnet-backend-engineer", item.GetProperty("profileKey").GetString());
            Assert.Equal(".NET Backend Engineer", item.GetProperty("profileDisplayName").GetString());
            Assert.Equal("Scored below target in your latest practice drill.", item.GetProperty("description").GetString());
        }
    }

    [Fact]
    public async Task Practice_missing_evaluated_at_uses_updated_at()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-practice-null-evaluated");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var source = await SeedEndedInterviewAsync(userId, "dotnet-backend-engineer");
        await SeedPracticeDrillAsync(
            userId,
            source.InterviewId,
            source.TurnId,
            null,
            null,
            source.CareerProfileId,
            source.CareerProfileVersionId,
            "Question?",
            "dotnet.async-concurrency",
            PracticeDrillStatuses.Evaluated,
            EvaluationJson((6, true), (7, true)),
            null,
            Base);

        var queue = await GetReviewAsync(client);
        var item = Assert.Single(queue.GetProperty("items").EnumerateArray());
        Assert.Equal(Base, item.GetProperty("dueAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Practice_completion_suppresses_for_two_days()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-practice-suppress");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var source = await SeedEndedInterviewAsync(userId, "dotnet-backend-engineer");
        var drillId = await SeedPracticeDrillAsync(
            userId,
            source.InterviewId,
            source.TurnId,
            null,
            null,
            source.CareerProfileId,
            source.CareerProfileVersionId,
            "Question?",
            "dotnet.async-concurrency",
            PracticeDrillStatuses.Evaluated,
            EvaluationJson((6, true), (7, true)),
            Base);
        var key = drillId.ToString("D").ToLowerInvariant();

        var first = await CompleteAsync(client, token, "practice_drill", key);
        Assert.Equal("practice_drill", first.GetProperty("source").GetString());
        Assert.Equal(key, first.GetProperty("itemKey").GetString());
        Assert.Equal(Base, first.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(
            Base + ReviewQueueRules.WeakReviewInterval,
            first.GetProperty("nextReviewAt").GetDateTimeOffset());

        clock.Now = Base.AddHours(1);
        var second = await CompleteAsync(client, token, "practice_drill", key);
        Assert.Equal(Base, second.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(
            Base + ReviewQueueRules.WeakReviewInterval,
            second.GetProperty("nextReviewAt").GetDateTimeOffset());

        clock.Now = Base.AddDays(1);
        var hidden = await GetReviewAsync(client);
        Assert.Equal(0, hidden.GetProperty("totalCount").GetInt32());
        Assert.Empty(hidden.GetProperty("items").EnumerateArray());

        clock.Now = Base + ReviewQueueRules.WeakReviewInterval;
        var dueAgain = await GetReviewAsync(client);
        Assert.Equal(1, dueAgain.GetProperty("totalCount").GetInt32());
        Assert.Single(dueAgain.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Practice_completion_404s_and_400()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var emailA = UniqueEmail("weak-practice-complete-a");
        var emailB = UniqueEmail("weak-practice-complete-b");
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: emailA);
        await ApiClient.SignedInAsync(host, email: emailB);
        var userIdA = await UserIdAsync(emailA);
        var userIdB = await UserIdAsync(emailB);

        var invalid = await ApiClient.SendAsync(
            clientA,
            HttpMethod.Post,
            "/api/v1/review/complete",
            tokenA,
            new { source = "practice_drill", itemKey = "not-a-guid" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var invalidBody = await ApiClient.ReadJson(invalid);
        Assert.Equal(
            "Choose a review item.",
            invalidBody.GetProperty("errors").GetProperty("itemKey").EnumerateArray().Single().GetString());

        var unknownKey = Guid.NewGuid().ToString("D");
        await AssertNotFoundAsync(clientA, tokenA, "practice_drill", unknownKey);

        var answeredSource = await SeedEndedInterviewAsync(userIdA, "dotnet-backend-engineer");
        var answeredId = await SeedPracticeDrillAsync(
            userIdA,
            answeredSource.InterviewId,
            answeredSource.TurnId,
            null,
            null,
            answeredSource.CareerProfileId,
            answeredSource.CareerProfileVersionId,
            "Answered?",
            "dotnet.async-concurrency",
            PracticeDrillStatuses.Answered,
            EvaluationJson((4, true), (4, true)),
            Base);
        await AssertNotFoundAsync(clientA, tokenA, "practice_drill", answeredId.ToString("D").ToLowerInvariant());

        var supersededSource = await SeedEndedInterviewAsync(userIdA, "dotnet-backend-engineer");
        var olderId = await SeedPracticeDrillAsync(
            userIdA,
            supersededSource.InterviewId,
            supersededSource.TurnId,
            null,
            null,
            supersededSource.CareerProfileId,
            supersededSource.CareerProfileVersionId,
            "Superseded?",
            "dotnet.async-concurrency",
            PracticeDrillStatuses.Evaluated,
            EvaluationJson((5, true), (5, true)),
            Base);
        await SeedPracticeDrillAsync(
            userIdA,
            supersededSource.InterviewId,
            supersededSource.TurnId,
            null,
            null,
            supersededSource.CareerProfileId,
            supersededSource.CareerProfileVersionId,
            "Superseded?",
            "dotnet.async-concurrency",
            PracticeDrillStatuses.Evaluated,
            EvaluationJson((5, true), (6, true)),
            Base.AddHours(1));
        await AssertNotFoundAsync(clientA, tokenA, "practice_drill", olderId.ToString("D").ToLowerInvariant());

        var strongSource = await SeedEndedInterviewAsync(userIdA, "dotnet-backend-engineer");
        var strongId = await SeedPracticeDrillAsync(
            userIdA,
            strongSource.InterviewId,
            strongSource.TurnId,
            null,
            null,
            strongSource.CareerProfileId,
            strongSource.CareerProfileVersionId,
            "Strong?",
            "dotnet.async-concurrency",
            PracticeDrillStatuses.Evaluated,
            EvaluationJson((8, true), (8, true)),
            Base);
        await AssertNotFoundAsync(clientA, tokenA, "practice_drill", strongId.ToString("D").ToLowerInvariant());

        var otherSource = await SeedEndedInterviewAsync(userIdB, "dotnet-backend-engineer");
        var otherId = await SeedPracticeDrillAsync(
            userIdB,
            otherSource.InterviewId,
            otherSource.TurnId,
            null,
            null,
            otherSource.CareerProfileId,
            otherSource.CareerProfileVersionId,
            "Other user?",
            "dotnet.async-concurrency",
            PracticeDrillStatuses.Evaluated,
            EvaluationJson((5, true), (5, true)),
            Base);
        await AssertNotFoundAsync(clientA, tokenA, "practice_drill", otherId.ToString("D").ToLowerInvariant());
    }

    [Fact]
    public async Task Practice_completion_does_not_change_drills()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var email = UniqueEmail("weak-practice-snapshot");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        var userId = await UserIdAsync(email);
        var source = await SeedEndedInterviewAsync(userId, "dotnet-backend-engineer");
        var drillId = await SeedPracticeDrillAsync(
            userId,
            source.InterviewId,
            source.TurnId,
            null,
            null,
            source.CareerProfileId,
            source.CareerProfileVersionId,
            "Question?",
            "dotnet.async-concurrency",
            PracticeDrillStatuses.Evaluated,
            EvaluationJson((6, true), (7, true)),
            Base);

        var before = await SnapshotDrillsAsync(userId);
        await CompleteAsync(client, token, "practice_drill", drillId.ToString("D").ToLowerInvariant());
        var after = await SnapshotDrillsAsync(userId);

        Assert.Equal(before, after);
        Assert.Single(before);
        await WithUserDbAsync(userId, async db =>
        {
            var completion = await db.ReviewCompletions.SingleAsync(Ct);
            Assert.Equal("practice_drill", completion.Source);
            Assert.Equal(drillId.ToString("D").ToLowerInvariant(), completion.ItemKey);
            return true;
        });
    }

    [Fact]
    public async Task Practice_other_user_drills_never_appear()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClock(clock);
        var emailA = UniqueEmail("weak-practice-other-a");
        var emailB = UniqueEmail("weak-practice-other-b");
        var (clientA, _) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, _) = await ApiClient.SignedInAsync(host, email: emailB);
        var userIdA = await UserIdAsync(emailA);
        var userIdB = await UserIdAsync(emailB);
        var sourceA = await SeedEndedInterviewAsync(userIdA, "dotnet-backend-engineer");
        var drillA = await SeedPracticeDrillAsync(
            userIdA,
            sourceA.InterviewId,
            sourceA.TurnId,
            null,
            null,
            sourceA.CareerProfileId,
            sourceA.CareerProfileVersionId,
            "Question A?",
            "dotnet.async-concurrency",
            PracticeDrillStatuses.Evaluated,
            EvaluationJson((5, true), (5, true)),
            Base);
        var sourceB = await SeedEndedInterviewAsync(userIdB, "dotnet-backend-engineer");
        var drillB = await SeedPracticeDrillAsync(
            userIdB,
            sourceB.InterviewId,
            sourceB.TurnId,
            null,
            null,
            sourceB.CareerProfileId,
            sourceB.CareerProfileVersionId,
            "Question B?",
            "dotnet.async-concurrency",
            PracticeDrillStatuses.Evaluated,
            EvaluationJson((5, true), (5, true)),
            Base);

        var queueA = await GetReviewAsync(clientA);
        var itemA = Assert.Single(queueA.GetProperty("items").EnumerateArray());
        Assert.Equal(drillA.ToString("D").ToLowerInvariant(), itemA.GetProperty("itemKey").GetString());

        var queueB = await GetReviewAsync(clientB);
        var itemB = Assert.Single(queueB.GetProperty("items").EnumerateArray());
        Assert.Equal(drillB.ToString("D").ToLowerInvariant(), itemB.GetProperty("itemKey").GetString());
    }

    [Fact]
    public async Task Export_contains_weak_evidence_completions_and_is_isolated()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClockAndDocumentFakes(clock);
        var emailA = UniqueEmail("weak-export-a");
        var emailB = UniqueEmail("weak-export-b");
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, email: emailA);
        var (clientB, _) = await ApiClient.SignedInAsync(host, email: emailB);
        var userIdA = await UserIdAsync(emailA);

        var (codingKey, practiceKey) = await SeedAndCompleteWeakItemsAsync(userIdA, clientA, tokenA);

        var exportAResponse = await clientA.GetAsync("/api/v1/account/export", Ct);
        Assert.Equal(HttpStatusCode.OK, exportAResponse.StatusCode);
        var exportAText = await exportAResponse.Content.ReadAsStringAsync(Ct);
        Assert.Contains("\"coding_attempt\"", exportAText, StringComparison.Ordinal);
        Assert.Contains("\"practice_drill\"", exportAText, StringComparison.Ordinal);
        Assert.Contains(codingKey, exportAText, StringComparison.Ordinal);
        Assert.Contains(practiceKey, exportAText, StringComparison.Ordinal);
        using (var document = JsonDocument.Parse(exportAText))
        {
            var rows = document.RootElement.GetProperty("reviewCompletions").EnumerateArray().ToList();
            Assert.Equal(2, rows.Count);
        }

        var exportBResponse = await clientB.GetAsync("/api/v1/account/export", Ct);
        Assert.Equal(HttpStatusCode.OK, exportBResponse.StatusCode);
        var exportBText = await exportBResponse.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain(codingKey, exportBText, StringComparison.Ordinal);
        Assert.DoesNotContain(practiceKey, exportBText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Delete_all_data_removes_weak_evidence_completions_and_keeps_other_user()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClockAndDocumentFakes(clock);
        var issuedAt = Base.ToString("O", CultureInfo.InvariantCulture);
        var emailA = UniqueEmail("weak-delete-data-a");
        var emailB = UniqueEmail("weak-delete-data-b");
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, issuedAt: issuedAt, email: emailA);
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, issuedAt: issuedAt, email: emailB);
        var userIdA = await UserIdAsync(emailA);
        var userIdB = await UserIdAsync(emailB);
        await SeedAndCompleteWeakItemsAsync(userIdA, clientA, tokenA);
        await SeedAndCompleteWeakItemsAsync(userIdB, clientB, tokenB);

        var deleted = await ApiClient.SendAsync(
            clientA,
            HttpMethod.Delete,
            "/api/v1/data",
            tokenA,
            new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        Assert.Equal(0, await WithUserDbAsync(userIdA, db => db.ReviewCompletions.CountAsync(Ct)));
        await WithUserDbAsync(userIdB, async db =>
        {
            var sources = await db.ReviewCompletions
                .Select(row => row.Source)
                .OrderBy(source => source)
                .ToListAsync(Ct);
            Assert.Equal(["coding_attempt", "practice_drill"], sources);
            return true;
        });
    }

    [Fact]
    public async Task Account_delete_removes_weak_evidence_completions_and_keeps_other_user()
    {
        var clock = new MutableTimeProvider(Base);
        using var host = HostWithClockAndDocumentFakes(clock);
        var issuedAt = Base.ToString("O", CultureInfo.InvariantCulture);
        var emailA = UniqueEmail("weak-account-delete-a");
        var emailB = UniqueEmail("weak-account-delete-b");
        var (clientA, tokenA) = await ApiClient.SignedInAsync(host, issuedAt: issuedAt, email: emailA);
        var (clientB, tokenB) = await ApiClient.SignedInAsync(host, issuedAt: issuedAt, email: emailB);
        var userIdA = await UserIdAsync(emailA);
        var userIdB = await UserIdAsync(emailB);
        await SeedAndCompleteWeakItemsAsync(userIdA, clientA, tokenA);
        await SeedAndCompleteWeakItemsAsync(userIdB, clientB, tokenB);

        var deleted = await ApiClient.SendAsync(
            clientA,
            HttpMethod.Delete,
            "/api/v1/account",
            tokenA,
            new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        await using (var db = factory.CreateDbContext())
        {
            var remainingA = await db.Database
                .SqlQuery<Guid>($"SELECT id FROM review_completions WHERE user_id = {userIdA}")
                .ToListAsync(Ct);
            Assert.Empty(remainingA);
            var remainingB = await db.Database
                .SqlQuery<Guid>($"SELECT id FROM review_completions WHERE user_id = {userIdB}")
                .ToListAsync(Ct);
            Assert.Equal(2, remainingB.Count);
        }

        await WithUserDbAsync(userIdB, async db =>
        {
            var sources = await db.ReviewCompletions
                .Select(row => row.Source)
                .OrderBy(source => source)
                .ToListAsync(Ct);
            Assert.Equal(["coding_attempt", "practice_drill"], sources);
            return true;
        });
    }

    private async Task<(string CodingKey, string PracticeKey)> SeedAndCompleteWeakItemsAsync(
        Guid userId,
        HttpClient client,
        string token)
    {
        await SeedCodingAttemptAsync(userId, "distinct-in-order", "failed", 2, 5, Base);
        var source = await SeedEndedInterviewAsync(userId, "dotnet-backend-engineer");
        var drillId = await SeedPracticeDrillAsync(
            userId,
            source.InterviewId,
            source.TurnId,
            null,
            null,
            source.CareerProfileId,
            source.CareerProfileVersionId,
            "Question?",
            "dotnet.async-concurrency",
            PracticeDrillStatuses.Evaluated,
            EvaluationJson((6, true), (7, true)),
            Base);
        var practiceKey = drillId.ToString("D").ToLowerInvariant();
        await CompleteAsync(client, token, "coding_attempt", CodingKey);
        await CompleteAsync(client, token, "practice_drill", practiceKey);
        return (CodingKey, practiceKey);
    }

    private static async Task CleanupAsync(AppDbContext db)
    {
        await db.Database.ExecuteSqlAsync(
            $"""
            DELETE FROM review_completions;
            DELETE FROM study_explain_back_attempts;
            DELETE FROM glossary_term_progress;
            DELETE FROM prep_bank_progress;
            DELETE FROM practice_drills;
            DELETE FROM prep_briefs;
            DELETE FROM coding_attempts;
            DELETE FROM interview_turn_hints;
            DELETE FROM interview_turns;
            DELETE FROM interviews;
            DELETE FROM job_descriptions;
            """,
            Ct);
    }

    private WebApplicationFactory<Program> HostWithClock(TimeProvider clock) =>
        factory.WithConfig().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton(clock)));

    private WebApplicationFactory<Program> HostWithClockAndDocumentFakes(TimeProvider clock) =>
        factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage())
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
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

    private async Task ExecuteUserDbAsync(Guid userId, Func<AppDbContext, Task> action) =>
        await WithUserDbAsync(userId, async db =>
        {
            await action(db);
            return true;
        });

    private async Task SeedCodingAttemptAsync(
        Guid userId,
        string challengeKey,
        string status,
        int passed,
        int total,
        DateTimeOffset createdAt,
        string? profileKey = null)
    {
        var effectiveProfileKey = profileKey
            ?? CodingChallengeCatalog.Find(challengeKey)?.Challenge.CareerProfileKey
            ?? "dotnet-backend-engineer";
        await ExecuteUserDbAsync(userId, async db =>
        {
            db.CodingAttempts.Add(new CodingAttempt
            {
                Id = Guid.NewGuid(),
                ChallengeKey = challengeKey,
                Language = "csharp",
                CareerProfileKey = effectiveProfileKey,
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

    private async Task<Guid> SeedPracticeDrillAsync(
        Guid userId,
        Guid? sourceInterviewId,
        Guid? sourceTurnId,
        Guid? sourcePrepBriefId,
        int? sourceQuestionIndex,
        Guid careerProfileId,
        Guid careerProfileVersionId,
        string question,
        string competencyKey,
        string status,
        string? evaluationJson,
        DateTimeOffset? evaluatedAt,
        DateTimeOffset? updatedAt = null,
        Guid? drillId = null)
    {
        var seededDrillId = drillId ?? Guid.NewGuid();
        var isPrepBrief = sourcePrepBriefId is not null;
        await ExecuteUserDbAsync(userId, async db =>
        {
            db.PracticeDrills.Add(new PracticeDrill
            {
                Id = seededDrillId,
                SourceInterviewId = sourceInterviewId,
                SourceTurnId = sourceTurnId,
                SourcePrepBriefId = sourcePrepBriefId,
                SourceQuestionIndex = sourceQuestionIndex,
                CareerProfileId = careerProfileId,
                CareerProfileVersionId = careerProfileVersionId,
                Question = question,
                CompetencyKey = competencyKey,
                QuestionType = isPrepBrief ? "behavioral" : "concept",
                TargetLevel = isPrepBrief ? "ai_assessed" : "mid",
                JudgedLevel = "mid",
                Status = status,
                Evaluation = evaluationJson,
                EvaluatedAt = evaluatedAt,
                CreatedAt = evaluatedAt ?? Base,
                UpdatedAt = updatedAt ?? evaluatedAt ?? Base,
            });
            await db.SaveChangesAsync(Ct);
        });
        return seededDrillId;
    }

    private async Task<InterviewSource> SeedEndedInterviewAsync(Guid userId, string profileKey)
    {
        await using var lookup = factory.CreateDbContext();
        var profile = await lookup.CareerProfiles
            .AsNoTracking()
            .SingleAsync(row => row.ProfileKey == profileKey, Ct);
        var version = await lookup.CareerProfileVersions
            .AsNoTracking()
            .SingleAsync(
                row => row.CareerProfileId == profile.Id
                    && row.VersionNumber == profile.CurrentVersionNumber
                    && row.Status == "published",
                Ct);
        var interviewId = Guid.NewGuid();
        var turnId = Guid.NewGuid();
        await ExecuteUserDbAsync(userId, async db =>
        {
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
        return new InterviewSource(interviewId, turnId, profile.Id, version.Id);
    }

    private async Task<PrepBriefSource> SeedPrepBriefAsync(Guid userId)
    {
        await using var lookup = factory.CreateDbContext();
        var profile = await lookup.CareerProfiles
            .AsNoTracking()
            .SingleAsync(row => row.ProfileKey == "dotnet-backend-engineer", Ct);
        var version = await lookup.CareerProfileVersions
            .AsNoTracking()
            .SingleAsync(
                row => row.CareerProfileId == profile.Id
                    && row.VersionNumber == profile.CurrentVersionNumber
                    && row.Status == "published",
                Ct);
        var jobId = Guid.NewGuid();
        var jobVersionId = Guid.NewGuid();
        var briefId = Guid.NewGuid();
        await ExecuteUserDbAsync(userId, async db =>
        {
            db.JobDescriptions.Add(new JobDescription
            {
                Id = jobId,
                Title = "Backend Engineer",
                Company = "Acme",
                Status = "active",
                LatestVersionNumber = 1,
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            db.JobDescriptionVersions.Add(new JobDescriptionVersion
            {
                Id = jobVersionId,
                JobDescriptionId = jobId,
                VersionNumber = 1,
                RawText = "Build APIs.",
                Analysis = "{}",
                AnalysisStatus = "completed",
                ParserVersion = "paste-1",
                PromptVersion = "jd-analysis-1",
                ModelId = "test-economy",
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            db.PrepBriefs.Add(new PrepBrief
            {
                Id = briefId,
                JobDescriptionVersionId = jobVersionId,
                ResumeVersionId = null,
                CareerProfileId = profile.Id,
                InputHash = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"),
                PromptVersion = "prep-brief-1",
                ModelId = "test-reasoning",
                Content = """{"summary":"fit","requirements":[],"gaps":[],"likelyQuestions":[],"studyActions":[]}""",
                CreatedAt = Base,
                UpdatedAt = Base,
            });
            await db.SaveChangesAsync(Ct);
        });
        return new PrepBriefSource(briefId, jobId, profile.Id, version.Id);
    }

    private static string EvaluationJson(params (int? Score, bool Assessed)[] dimensions)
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

    private async Task<List<PracticeDrillSnapshot>> SnapshotDrillsAsync(Guid userId) =>
        await WithUserDbAsync(userId, async db =>
            await db.PracticeDrills
                .AsNoTracking()
                .OrderBy(row => row.Id)
                .Select(row => new PracticeDrillSnapshot(
                    row.UserId,
                    row.Id,
                    row.SourceInterviewId,
                    row.SourceTurnId,
                    row.SourcePrepBriefId,
                    row.SourceQuestionIndex,
                    row.CareerProfileId,
                    row.CareerProfileVersionId,
                    row.Question,
                    row.CompetencyKey,
                    row.QuestionType,
                    row.TargetLevel,
                    row.JudgedLevel,
                    row.Status,
                    row.AnswerId,
                    row.Answer,
                    row.AnsweredAt,
                    row.Evaluation,
                    row.ModelId,
                    row.PromptVersion,
                    row.EvaluatedAt,
                    row.CreatedAt,
                    row.UpdatedAt))
                .ToListAsync(Ct));

    private static string UniqueEmail(string prefix) => $"{prefix}-{Guid.NewGuid():N}@example.test";

    private static async Task<JsonElement> GetReviewAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/v1/review", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static async Task<JsonElement> CompleteAsync(
        HttpClient client,
        string token,
        string source,
        string itemKey)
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

    private static async Task AssertNotFoundAsync(
        HttpClient client,
        string token,
        string source,
        string itemKey)
    {
        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/review/complete",
            token,
            new { source, itemKey });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("REVIEW_ITEM_NOT_FOUND", body.GetProperty("code").GetString());
        Assert.Equal("Review item not found.", body.GetProperty("detail").GetString());
    }

    private sealed record CodingAttemptSnapshot(
        Guid UserId,
        Guid Id,
        string ChallengeKey,
        string Language,
        string CareerProfileKey,
        string Code,
        string Status,
        int PassedTests,
        int TotalTests,
        string Result,
        string? Feedback,
        string? FeedbackPromptVersion,
        string? FeedbackModelId,
        DateTimeOffset? FeedbackAt,
        DateTimeOffset CreatedAt);

    private sealed record InterviewSource(
        Guid InterviewId,
        Guid TurnId,
        Guid CareerProfileId,
        Guid CareerProfileVersionId);

    private sealed record PrepBriefSource(
        Guid PrepBriefId,
        Guid JobDescriptionId,
        Guid CareerProfileId,
        Guid CareerProfileVersionId);

    private sealed record PracticeDrillSnapshot(
        Guid UserId,
        Guid Id,
        Guid? SourceInterviewId,
        Guid? SourceTurnId,
        Guid? SourcePrepBriefId,
        int? SourceQuestionIndex,
        Guid CareerProfileId,
        Guid CareerProfileVersionId,
        string Question,
        string CompetencyKey,
        string QuestionType,
        string TargetLevel,
        string JudgedLevel,
        string Status,
        Guid? AnswerId,
        string? Answer,
        DateTimeOffset? AnsweredAt,
        string? Evaluation,
        string? ModelId,
        string? PromptVersion,
        DateTimeOffset? EvaluatedAt,
        DateTimeOffset CreatedAt,
        DateTimeOffset UpdatedAt);
}
