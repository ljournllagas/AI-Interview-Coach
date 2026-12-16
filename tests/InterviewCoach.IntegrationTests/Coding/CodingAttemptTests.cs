using System.Net;
using System.Text;
using System.Text.Json;
using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Documents;
using InterviewCoach.Infrastructure.Coding;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using InterviewCoach.IntegrationTests.Interviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.Coding;

[Collection("api")]
public sealed class CodingAttemptTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private sealed class FakeRunner : ICodeExecutionRunner
    {
        public List<CodeExecutionRequest> Requests { get; } = [];

        public CodeExecutionResult Result { get; set; } = Passed();

        public Exception? Failure { get; set; }

        public Task<CodeExecutionResult> RunAsync(CodeExecutionRequest request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            if (Failure is not null) throw Failure;
            return Task.FromResult(Result);
        }

        public static CodeExecutionResult Passed() => new(
            CodeExecutionStatus.Passed,
            4,
            4,
            Enumerable.Range(0, 4).Select(index => new CodeTestResult($"test {index}", true, "")).ToList(),
            null,
            null,
            false);

        public static CodeExecutionResult Failed() => new(
            CodeExecutionStatus.Failed,
            2,
            4,
            [new CodeTestResult("test 0", true, ""), new CodeTestResult("test 1", false, "Output did not match expected behavior."), new CodeTestResult("test 2", true, ""), new CodeTestResult("test 3", false, "Output did not match expected behavior.")],
            null,
            null,
            false);

        public static CodeExecutionResult CompileError() => new(
            CodeExecutionStatus.CompileError,
            0,
            4,
            [],
            "Solution could not be compiled.",
            null,
            false);
    }

    private static async Task AssertProblem(HttpResponseMessage response, HttpStatusCode status, string code, string detail)
    {
        Assert.Equal(status, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal(code, body.GetProperty("code").GetString());
        Assert.Equal(detail, body.GetProperty("detail").GetString());
    }

    private static async Task AssertValidation(HttpResponseMessage response, string field, string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        var messages = body.GetProperty("errors").GetProperty(field).EnumerateArray().Select(item => item.GetString() ?? "").ToList();
        Assert.Contains(message, messages);
    }

    [Fact]
    public async Task Challenges_and_attempt_api_validation_and_status_shapes()
    {
        var runner = new FakeRunner();
        using var host = Factory.WithCodingRunner(runner);
        var (client, token) = await ApiClient.SignedInAsync(host);

        using var anonymous = host.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/coding-challenges", Ct)).StatusCode);

        var challengesResponse = await client.GetAsync("/api/v1/coding-challenges", Ct);
        Assert.Equal(HttpStatusCode.OK, challengesResponse.StatusCode);
        var rawChallenges = await challengesResponse.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain("harness", rawChallenges, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("referenceSolution", rawChallenges, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("entryPoint", rawChallenges, StringComparison.OrdinalIgnoreCase);
        var challenges = await ApiClient.ReadJson(challengesResponse);
        Assert.Equal(JsonValueKind.Array, challenges.ValueKind);
        Assert.Equal(4, challenges.GetArrayLength());

        await AssertValidation(
            await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/coding-attempts", token, new { challengeKey = " ", code = "x = 1" }),
            "challengeKey",
            "Choose a coding challenge.");
        await AssertProblem(
            await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/coding-attempts", token, new { challengeKey = "missing", code = "x = 1" }),
            HttpStatusCode.NotFound,
            "CODING_CHALLENGE_NOT_FOUND",
            "Coding challenge not found.");
        await AssertValidation(
            await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/coding-attempts", token, new { challengeKey = "top-k-tokens", code = "  " }),
            "code",
            "Write between 1 and 20,000 characters.");
        await AssertValidation(
            await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/coding-attempts", token, new { challengeKey = "top-k-tokens", code = new string('a', 20_001) }),
            "code",
            "Write between 1 and 20,000 characters.");
        await AssertValidation(
            await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/coding-attempts", token, new { }),
            "challengeKey",
            "Choose a coding challenge.");
        Assert.Equal(HttpStatusCode.BadRequest, (await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/coding-attempts", null, new { challengeKey = "top-k-tokens", code = "x = 1" })).StatusCode);
        using var nonString = new HttpRequestMessage(HttpMethod.Post, "/api/v1/coding-attempts");
        nonString.Headers.Add("X-CSRF-TOKEN", token);
        nonString.Content = new StringContent("""{"challengeKey":1,"code":[]}""", Encoding.UTF8, "application/json");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(nonString, Ct)).StatusCode);
        using var malformed = new HttpRequestMessage(HttpMethod.Post, "/api/v1/coding-attempts");
        malformed.Headers.Add("X-CSRF-TOKEN", token);
        malformed.Content = new StringContent("not-json", Encoding.UTF8, "application/json");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(malformed, Ct)).StatusCode);
        using var empty = new HttpRequestMessage(HttpMethod.Post, "/api/v1/coding-attempts");
        empty.Headers.Add("X-CSRF-TOKEN", token);
        empty.Content = new StringContent("", Encoding.UTF8, "application/json");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(empty, Ct)).StatusCode);
        Assert.Empty(runner.Requests);
    }

    [Fact]
    public async Task Attempts_persist_views_previous_attempt_and_delete_all()
    {
        var runner = new FakeRunner();
        using var host = Factory.WithCodingRunner(runner);
        var (client, token) = await ApiClient.SignedInAsync(host);

        var firstResponse = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/coding-attempts",
            token,
            new { challengeKey = "distinct-in-order", code = "  public static class Solution { }  " });
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        var first = await ApiClient.ReadJson(firstResponse);
        var firstId = first.GetProperty("id").GetGuid();
        Assert.Equal($"/api/v1/coding-attempts/{firstId}", firstResponse.Headers.Location?.OriginalString);
        Assert.Equal("distinct-in-order", first.GetProperty("challengeKey").GetString());
        Assert.Equal("Distinct values in order", first.GetProperty("challengeTitle").GetString());
        Assert.Equal("csharp", first.GetProperty("language").GetString());
        Assert.Equal("dotnet-backend-engineer", first.GetProperty("careerProfileKey").GetString());
        Assert.Equal("passed", first.GetProperty("status").GetString());
        Assert.Equal(4, first.GetProperty("passedTests").GetInt32());
        Assert.Equal(4, first.GetProperty("totalTests").GetInt32());
        Assert.Equal(4, first.GetProperty("tests").GetArrayLength());
        Assert.False(first.TryGetProperty("code", out _));
        Assert.Equal(JsonValueKind.Null, first.GetProperty("previousAttempt").ValueKind);
        Assert.Equal("public static class Solution { }", runner.Requests[0].Code);

        runner.Result = FakeRunner.CompileError();
        var secondResponse = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/coding-attempts",
            token,
            new { challengeKey = "distinct-in-order", code = "bad" });
        var second = await ApiClient.ReadJson(secondResponse);
        var secondId = second.GetProperty("id").GetGuid();
        Assert.Equal("compile_error", second.GetProperty("status").GetString());
        Assert.Equal("Solution could not be compiled.", second.GetProperty("compileError").GetString());
        Assert.Equal(firstId, second.GetProperty("previousAttempt").GetProperty("id").GetGuid());
        Assert.Equal("passed", second.GetProperty("previousAttempt").GetProperty("status").GetString());

        var read = await ApiClient.ReadJson(await client.GetAsync($"/api/v1/coding-attempts/{secondId}", Ct));
        Assert.Equal("compile_error", read.GetProperty("status").GetString());
        Assert.False(read.TryGetProperty("code", out _));
        await AssertProblem(
            await client.GetAsync($"/api/v1/coding-attempts/{Guid.NewGuid()}", Ct),
            HttpStatusCode.NotFound,
            "CODING_ATTEMPT_NOT_FOUND",
            "Coding attempt not found.");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/coding-attempts/not-a-guid", Ct)).StatusCode);

        await using (var db = Factory.CreateDbContext())
        {
            var row = await db.CodingAttempts.AsNoTracking().SingleAsync(item => item.Id == firstId, Ct);
            Assert.Equal("passed", row.Status);
            Assert.Equal("public static class Solution { }", row.Code);
            using var stored = JsonDocument.Parse(row.Result);
            Assert.Equal("passed", stored.RootElement.GetProperty("status").GetString());
            Assert.DoesNotContain("nonce", row.Result, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, await db.Interviews.CountAsync(Ct));
            Assert.Equal(0, await db.AiUsageLedger.CountAsync(Ct));
        }

        var deleted = await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/data", token, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await using (var check = Factory.CreateDbContext())
        {
            Assert.Equal(0, await check.CodingAttempts.CountAsync(Ct));
        }
    }

    [Fact]
    public async Task Runner_unavailable_and_cancellation_store_no_row()
    {
        var runner = new FakeRunner { Failure = new CodeRunnerUnavailableException("down") };
        using var host = Factory.WithCodingRunner(runner);
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/coding-attempts",
            token,
            new { challengeKey = "top-k-tokens", code = "def top_k_tokens(text, k):\n    return []\n" });
        await AssertProblem(response, HttpStatusCode.ServiceUnavailable, "CODING_RUNNER_UNAVAILABLE", "The code runner is unavailable. Try again.");
        await using (var check = Factory.CreateDbContext())
        {
            Assert.Equal(0, await check.CodingAttempts.CountAsync(Ct));
        }

        runner.Failure = new OperationCanceledException();
        using var scope = host.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<CodingAttemptService>();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.SubmitAsync(new CodingAttemptInput("top-k-tokens", "def top_k_tokens(text, k):\n    return []\n"), Ct));
        await using (var check = Factory.CreateDbContext())
        {
            Assert.Equal(0, await check.CodingAttempts.CountAsync(Ct));
        }
    }
}
