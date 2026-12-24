using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Coding;
using InterviewCoach.Domain.Coding;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Coding;

[Collection("api-study")]
public sealed class CodingLearningTests(ApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ApiFactory Factory { get; } = factory;

    private sealed class FakeLearningRunner(bool unavailable) : ICodeExecutionRunner
    {
        public List<CodeExecutionRequest> Requests { get; } = [];

        public Task<CodeExecutionResult> RunAsync(CodeExecutionRequest request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            if (unavailable)
            {
                throw new CodeRunnerUnavailableException("The code runner is unavailable.");
            }

            throw new InvalidOperationException("The solution endpoint must not execute code.");
        }
    }

    [Fact]
    public async Task Challenge_list_returns_learning_metadata_without_hidden_solution_or_harness()
    {
        using var host = Factory.WithCodingRunner(new FakeLearningRunner(unavailable: false));
        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("learning-list"));
        using (client)
        {
            var response = await client.GetAsync("/api/v1/coding-challenges", Ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var raw = await response.Content.ReadAsStringAsync(Ct);
            Assert.DoesNotContain("referenceSolution", raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("harness", raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("entryPoint", raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("public static class Harness", raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("from solution import", raw, StringComparison.OrdinalIgnoreCase);

            var body = await ApiClient.ReadJson(response);
            Assert.Equal(JsonValueKind.Array, body.ValueKind);
            var items = body.EnumerateArray().ToList();
            Assert.Equal(81, items.Count);
            Assert.Equal(
                CodingChallengeCatalog.PublicViews.Select(view => view.Key).ToArray(),
                items.Select(item => item.GetProperty("key").GetString()).ToArray());

            foreach (var item in items)
            {
                var examples = item.GetProperty("examples");
                Assert.Equal(JsonValueKind.Array, examples.ValueKind);
                Assert.InRange(examples.GetArrayLength(), 2, 4);
                Assert.All(examples.EnumerateArray(), example =>
                {
                    Assert.False(string.IsNullOrWhiteSpace(example.GetProperty("input").GetString()));
                    Assert.False(string.IsNullOrWhiteSpace(example.GetProperty("output").GetString()));
                    Assert.False(string.IsNullOrWhiteSpace(example.GetProperty("explanation").GetString()));
                });
                var hints = item.GetProperty("hints");
                Assert.Equal(JsonValueKind.Array, hints.ValueKind);
                Assert.Equal(3, hints.GetArrayLength());
                Assert.All(hints.EnumerateArray(), hint => Assert.False(string.IsNullOrWhiteSpace(hint.GetString())));

                var key = item.GetProperty("key").GetString()!;
                var entry = CodingChallengeCatalog.Get(key);
                var learning = CodingLearningCatalog.Get(key);
                Assert.Equal(learning.Examples.Select(example => example.Output), examples.EnumerateArray().Select(example => example.GetProperty("output").GetString()));
                Assert.Equal(learning.Hints, hints.EnumerateArray().Select(hint => hint.GetString()));
                Assert.DoesNotContain(entry.Harness.ReferenceSolution, raw, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public async Task Solution_endpoint_requires_auth_onboarding_and_validates_unknown_challenge()
    {
        using var host = Factory.WithCodingRunner(new FakeLearningRunner(unavailable: false));
        using (var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        }))
        {
            var denied = await anonymous.GetAsync("/api/v1/coding-challenges/distinct-in-order/solution", Ct);
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        }

        var (onboardingClient, _) = await ApiClient.SignedInAsync(
            host,
            email: UniqueEmail("learning-onboarding"),
            completeOnboarding: false);
        using (onboardingClient)
        {
            var blocked = await onboardingClient.GetAsync("/api/v1/coding-challenges/distinct-in-order/solution", Ct);
            await AssertProblem(blocked, HttpStatusCode.Forbidden, "ONBOARDING_REQUIRED");
        }

        var (client, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("learning-unknown"));
        using (client)
        {
            await AssertProblem(
                await client.GetAsync("/api/v1/coding-challenges/no-such-challenge/solution", Ct),
                HttpStatusCode.NotFound,
                "CODING_CHALLENGE_NOT_FOUND",
                "Coding challenge not found.");
            await AssertProblem(
                await client.GetAsync("/api/v1/coding-challenges/%20%20/solution", Ct),
                HttpStatusCode.NotFound,
                "CODING_CHALLENGE_NOT_FOUND",
                "Coding challenge not found.");
        }
    }

    [Theory]
    [InlineData("passed")]
    [InlineData("failed")]
    [InlineData("compile_error")]
    [InlineData("runtime_error")]
    [InlineData("timeout")]
    public async Task Solution_is_locked_before_an_attempt_and_unlocks_for_each_attempt_status(string status)
    {
        using var host = Factory.WithCodingRunner(new FakeLearningRunner(unavailable: false));
        var email = UniqueEmail("learning-status");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        using (client)
        {
            await AssertProblem(
                await client.GetAsync("/api/v1/coding-challenges/distinct-in-order/solution", Ct),
                HttpStatusCode.Forbidden,
                "CODING_SOLUTION_LOCKED",
                "Run tests on this challenge at least once to unlock the reference solution.");
            await AssertProblem(
                await client.GetAsync("/api/v1/coding-challenges/%20distinct-in-order%20/solution", Ct),
                HttpStatusCode.Forbidden,
                "CODING_SOLUTION_LOCKED",
                "Run tests on this challenge at least once to unlock the reference solution.");

            var userId = await UserIdAsync(email);
            await SeedAttemptAsync(userId, "distinct-in-order", status, code: "SECRET_ATTEMPT_CODE_MARKER");

            var response = await client.GetAsync("/api/v1/coding-challenges/distinct-in-order/solution", Ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var raw = await response.Content.ReadAsStringAsync(Ct);
            Assert.DoesNotContain("SECRET_ATTEMPT_CODE_MARKER", raw, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_TEST_NAME", raw, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRET_MESSAGE", raw, StringComparison.Ordinal);
            Assert.DoesNotContain("harness", raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("entryPoint", raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("\"tests\"", raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("\"feedback\"", raw, StringComparison.OrdinalIgnoreCase);

            var body = await ApiClient.ReadJson(response);
            var entry = CodingChallengeCatalog.Get("distinct-in-order");
            var learning = CodingLearningCatalog.Get("distinct-in-order");
            Assert.Equal("distinct-in-order", body.GetProperty("challengeKey").GetString());
            Assert.Equal("csharp", body.GetProperty("language").GetString());
            Assert.Equal(entry.Harness.ReferenceSolution, body.GetProperty("referenceSolution").GetString());
            Assert.Equal(learning.Explanation, body.GetProperty("explanation").GetString());
            Assert.Equal(learning.TimeComplexity, body.GetProperty("timeComplexity").GetString());
            Assert.Equal(learning.SpaceComplexity, body.GetProperty("spaceComplexity").GetString());
            Assert.Equal(
                ["challengeKey", "language", "referenceSolution", "explanation", "timeComplexity", "spaceComplexity"],
                body.EnumerateObject().Select(property => property.Name).ToArray());
        }
    }

    [Fact]
    public async Task Solution_gate_is_isolated_by_user_challenge_and_profile()
    {
        using var host = Factory.WithCodingRunner(new FakeLearningRunner(unavailable: false));
        var emailA = UniqueEmail("learning-user-a");
        var (clientA, _) = await ApiClient.SignedInAsync(host, email: emailA);
        using (clientA)
        {
            var userIdA = await UserIdAsync(emailA);
            await SeedAttemptAsync(userIdA, "distinct-in-order", "failed");

            var unlocked = await clientA.GetAsync("/api/v1/coding-challenges/distinct-in-order/solution", Ct);
            Assert.Equal(HttpStatusCode.OK, unlocked.StatusCode);
        }

        var (clientB, _) = await ApiClient.SignedInAsync(host, email: UniqueEmail("learning-user-b"));
        using (clientB)
        {
            await AssertProblem(
                await clientB.GetAsync("/api/v1/coding-challenges/distinct-in-order/solution", Ct),
                HttpStatusCode.Forbidden,
                "CODING_SOLUTION_LOCKED",
                "Run tests on this challenge at least once to unlock the reference solution.");
        }

        var emailC = UniqueEmail("learning-user-c");
        var (clientC, _) = await ApiClient.SignedInAsync(host, email: emailC);
        using (clientC)
        {
            var userIdC = await UserIdAsync(emailC);
            await SeedAttemptAsync(userIdC, "cosine-similarity", "passed");
            await AssertProblem(
                await clientC.GetAsync("/api/v1/coding-challenges/distinct-in-order/solution", Ct),
                HttpStatusCode.Forbidden,
                "CODING_SOLUTION_LOCKED",
                "Run tests on this challenge at least once to unlock the reference solution.");
        }

        var emailD = UniqueEmail("learning-user-d");
        var (clientD, _) = await ApiClient.SignedInAsync(host, email: emailD);
        using (clientD)
        {
            var userIdD = await UserIdAsync(emailD);
            await SeedAttemptAsync(userIdD, "distinct-in-order", "passed", careerProfileKey: "ai-engineer");
            await AssertProblem(
                await clientD.GetAsync("/api/v1/coding-challenges/distinct-in-order/solution", Ct),
                HttpStatusCode.Forbidden,
                "CODING_SOLUTION_LOCKED",
                "Run tests on this challenge at least once to unlock the reference solution.");
        }
    }

    [Fact]
    public async Task Deleting_all_data_locks_solution_after_reonboarding()
    {
        using var host = Factory.WithCodingRunner(new FakeLearningRunner(unavailable: false));
        var email = UniqueEmail("learning-delete");
        var (client, token) = await ApiClient.SignedInAsync(host, email: email);
        using (client)
        {
            var userId = await UserIdAsync(email);
            await SeedAttemptAsync(userId, "top-k-tokens", "passed");
            var unlocked = await client.GetAsync("/api/v1/coding-challenges/top-k-tokens/solution", Ct);
            Assert.Equal(HttpStatusCode.OK, unlocked.StatusCode);

            var deleted = await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/data", token, new { confirm = "DELETE" });
            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

            await AssertProblem(
                await client.GetAsync("/api/v1/coding-challenges/top-k-tokens/solution", Ct),
                HttpStatusCode.Forbidden,
                "ONBOARDING_REQUIRED");
            await using (var check = Factory.CreateDbContextForUser(userId))
            {
                // The query filter reads the ambient UserContext, not this context's user, so scope by user id explicitly.
                Assert.Equal(0, await check.CodingAttempts.IgnoreQueryFilters().CountAsync(row => row.UserId == userId, Ct));
            }
        }

        var (reonboarded, _) = await ApiClient.SignedInAsync(host, email: email);
        using (reonboarded)
        {
            await AssertProblem(
                await reonboarded.GetAsync("/api/v1/coding-challenges/top-k-tokens/solution", Ct),
                HttpStatusCode.Forbidden,
                "CODING_SOLUTION_LOCKED",
                "Run tests on this challenge at least once to unlock the reference solution.");
        }
    }

    [Fact]
    public async Task Solution_endpoint_is_read_only_and_does_not_need_runner_or_consent()
    {
        var runner = new FakeLearningRunner(unavailable: true);
        var ai = new FakeAiProvider();
        using var host = Factory.WithCodingRunnerAndAi(runner, ai);
        var email = UniqueEmail("learning-readonly");
        var (client, _) = await ApiClient.SignedInAsync(host, email: email);
        using (client)
        {
            var userId = await UserIdAsync(email);

            await using (var db = Factory.CreateDbContext())
            {
                await db.Database.ExecuteSqlAsync($"UPDATE app_settings SET ai_consent_at = NULL, ai_consent_withdrawn_at = now()", Ct);
            }

            try
            {
                await AssertProblem(
                    await client.GetAsync("/api/v1/coding-challenges/normalize-features/solution", Ct),
                    HttpStatusCode.Forbidden,
                    "CODING_SOLUTION_LOCKED",
                    "Run tests on this challenge at least once to unlock the reference solution.");

                await SeedAttemptAsync(userId, "normalize-features", "failed");

                int attemptsBefore;
                int ledgerBefore;
                await using (var db = Factory.CreateDbContextForUser(userId))
                {
                    attemptsBefore = await db.CodingAttempts.CountAsync(Ct);
                    ledgerBefore = await db.AiUsageLedger.CountAsync(Ct);
                }

                string? consentVersionBefore;
                DateTimeOffset? consentAtBefore;
                DateTimeOffset? consentWithdrawnBefore;
                await using (var db = Factory.CreateDbContext())
                {
                    var settings = await db.AppSettings.AsNoTracking().SingleAsync(Ct);
                    consentVersionBefore = settings.AiConsentVersion;
                    consentAtBefore = settings.AiConsentAt;
                    consentWithdrawnBefore = settings.AiConsentWithdrawnAt;
                }

                var historyBefore = await client.GetAsync("/api/v1/coding-attempts/history?challengeKey=normalize-features", Ct);
                Assert.Equal(HttpStatusCode.OK, historyBefore.StatusCode);

                var solution = await client.GetAsync("/api/v1/coding-challenges/normalize-features/solution", Ct);
                Assert.Equal(HttpStatusCode.OK, solution.StatusCode);
                var body = await ApiClient.ReadJson(solution);
                Assert.Equal(CodingChallengeCatalog.Get("normalize-features").Harness.ReferenceSolution, body.GetProperty("referenceSolution").GetString());

                var historyAfter = await client.GetAsync("/api/v1/coding-attempts/history?challengeKey=normalize-features", Ct);
                Assert.Equal(HttpStatusCode.OK, historyAfter.StatusCode);
                var history = await ApiClient.ReadJson(historyAfter);
                Assert.Equal(1, history.GetArrayLength());
                Assert.Equal("failed", history[0].GetProperty("status").GetString());
                Assert.Equal("SECRET_ATTEMPT_CODE_MARKER", history[0].GetProperty("code").GetString());

                int attemptsAfter;
                int ledgerAfter;
                await using (var db = Factory.CreateDbContextForUser(userId))
                {
                    attemptsAfter = await db.CodingAttempts.CountAsync(Ct);
                    ledgerAfter = await db.AiUsageLedger.CountAsync(Ct);
                }

                Assert.Equal(attemptsBefore, attemptsAfter);
                Assert.Equal(ledgerBefore, ledgerAfter);
                await using (var db = Factory.CreateDbContext())
                {
                    var settings = await db.AppSettings.AsNoTracking().SingleAsync(Ct);
                    Assert.Equal(consentVersionBefore, settings.AiConsentVersion);
                    Assert.Equal(consentAtBefore, settings.AiConsentAt);
                    Assert.Equal(consentWithdrawnBefore, settings.AiConsentWithdrawnAt);
                }

                Assert.Empty(runner.Requests);
                Assert.Equal(0, ai.CallCount);
            }
            finally
            {
                await using var db = Factory.CreateDbContext();
                await db.Database.ExecuteSqlAsync(
                    $"UPDATE app_settings SET ai_consent_at = now(), ai_consent_version = '2026-12-23-report-explainer', ai_consent_withdrawn_at = NULL",
                    Ct);
            }
        }
    }

    private static async Task AssertProblem(
        HttpResponseMessage response,
        HttpStatusCode status,
        string code,
        string? detail = null)
    {
        Assert.Equal(status, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal(code, body.GetProperty("code").GetString());
        if (detail is not null)
        {
            Assert.Equal(detail, body.GetProperty("detail").GetString());
        }
    }

    private async Task<Guid> UserIdAsync(string email)
    {
        await using var db = Factory.CreateDbContext();
        return await db.Users
            .Where(row => row.Email == email)
            .Select(row => row.Id)
            .SingleAsync(Ct);
    }

    private async Task SeedAttemptAsync(
        Guid userId,
        string challengeKey,
        string status,
        string? careerProfileKey = null,
        string code = "SECRET_ATTEMPT_CODE_MARKER")
    {
        var entry = CodingChallengeCatalog.Get(challengeKey);
        await using var db = Factory.CreateDbContextForUser(userId);
        db.CodingAttempts.Add(new CodingAttempt
        {
            UserId = userId,
            Id = Guid.NewGuid(),
            ChallengeKey = entry.Challenge.Key,
            Language = entry.Challenge.Language,
            CareerProfileKey = careerProfileKey ?? entry.Challenge.CareerProfileKey,
            Code = code,
            Status = status,
            PassedTests = 0,
            TotalTests = 4,
            Result = $$"""{"status":"{{status}}","passedTests":0,"totalTests":4,"tests":[{"name":"SECRET_TEST_NAME","passed":false,"message":"SECRET_MESSAGE"}],"compileError":null,"runtimeError":null,"timedOut":false}""",
            CreatedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync(Ct);
    }

    private static string UniqueEmail(string prefix) => $"{prefix}-{Guid.NewGuid():N}@example.test";
}
