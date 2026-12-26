using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using InterviewCoach.IntegrationTests.Interviews;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.ScoreChecks;

[Collection("api-interviews")]
public sealed class ScoreCheckTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private const string Operation = "score-check";

    [Fact]
    public async Task A_score_check_compares_the_stored_evaluation_with_a_second_one_from_the_same_prompt()
    {
        var ai = Ai(first: 8, second: 5);
        var seeded = await SeedAsync(ai, hint: true);
        using var host = Host(ai);
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await PostAsync(client, token, seeded, "too_low");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal(seeded.TurnId, body.GetProperty("turnId").GetGuid());
        Assert.Equal("too_low", body.GetProperty("reason").GetString());
        Assert.Equal("differ", body.GetProperty("agreement").GetString());
        var first = body.GetProperty("first");
        Assert.Equal(8m, first.GetProperty("overall").GetDecimal());
        var dimension = Assert.Single(first.GetProperty("dimensions").EnumerateArray().ToList());
        Assert.Equal(8, dimension.GetProperty("score").GetInt32());
        Assert.Equal("first strength", first.GetProperty("strengths")[0].GetString());
        var second = body.GetProperty("second");
        Assert.Equal(5m, second.GetProperty("overall").GetDecimal());
        Assert.Equal("second strength", second.GetProperty("strengths")[0].GetString());

        var calls = ai.Calls.ToList();
        Assert.Equal(2, calls.Count);
        Assert.Equal(calls[0].SystemInstruction, calls[1].SystemInstruction);
        Assert.Equal(calls[0].UserContent, calls[1].UserContent);
        Assert.Equal(calls[0].ResponseJsonSchema, calls[1].ResponseJsonSchema);
        Assert.Equal(calls[0].TaskAlias, calls[1].TaskAlias);
        Assert.Equal(calls[0].InterviewId, calls[1].InterviewId);
        Assert.Contains("A saved hint.", calls[1].UserContent);
        Assert.StartsWith($"interview:{seeded.InterviewId}:score-check:{seeded.TurnId}:gen:", calls[1].OperationId);

        await using var db = Factory.CreateDbContext();
        var row = await db.ScoreChecks.AsNoTracking().SingleAsync(Ct);
        Assert.Equal((8m, 5m, "differ"), (row.FirstOverall, row.SecondOverall, row.Agreement));
        Assert.Equal((row.FirstModelId, row.FirstPromptVersion), (row.ModelId, row.PromptVersion));
        using var stored = JsonDocument.Parse(row.SecondScores);
        Assert.Equal(
            ["dimensions", "strengths", "weaknesses"],
            stored.RootElement.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task The_check_uses_the_judged_level_of_the_first_check()
    {
        var ai = Ai(first: 8, second: 8);
        var seeded = await SeedAsync(ai);
        await using (var db = Factory.CreateDbContext())
        {
            await db.AnswerEvaluations.Where(row => row.TurnId == seeded.TurnId)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.JudgedLevel, "architect"), Ct);
        }

        using var host = Host(ai);
        var (client, token) = await ApiClient.SignedInAsync(host);
        await PostAsync(client, token, seeded, "too_low");

        Assert.DoesNotContain("Architect", ai.Calls[0].UserContent, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Architect", ai.Calls[1].UserContent, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_theme_turn_asks_for_the_star_again_and_drops_it()
    {
        var ai = Ai(first: 7, second: 7);
        var seeded = await SeedAsync(ai, competencyKey: "behavioral.conflict", questionType: "behavioral");
        using var host = Host(ai);
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await PostAsync(client, token, seeded, "other");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Also return a star object", ai.Calls[1].UserContent);
        Assert.Equal(ai.Calls[0].UserContent, ai.Calls[1].UserContent);
        await using var db = Factory.CreateDbContext();
        var row = await db.ScoreChecks.AsNoTracking().SingleAsync(Ct);
        Assert.DoesNotContain("\"star\"", row.FirstScores);
        Assert.DoesNotContain("\"star\"", row.SecondScores);
    }

    [Fact]
    public async Task A_second_request_returns_the_stored_check_without_a_call()
    {
        var ai = Ai(first: 8, second: 8);
        var seeded = await SeedAsync(ai);
        using var host = Host(ai);
        var (client, token) = await ApiClient.SignedInAsync(host);

        var first = await (await PostAsync(client, token, seeded, "too_high")).Content.ReadAsStringAsync(Ct);
        var second = await PostAsync(client, token, seeded, "other");

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(first, await second.Content.ReadAsStringAsync(Ct));
        Assert.Equal(2, ai.Calls.Count);
    }

    [Fact]
    public async Task Two_requests_at_once_store_one_result_and_both_return_it()
    {
        var ai = Ai(first: 8, second: 8);
        var seeded = await SeedAsync(ai);
        var both = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var waiting = 0;
        ai.BeforeOperation = async operation =>
        {
            if (operation == Operation)
            {
                if (Interlocked.Increment(ref waiting) == 2)
                {
                    both.SetResult();
                }

                await both.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
            }
        };
        using var host = Host(ai);
        var (client, token) = await ApiClient.SignedInAsync(host);

        var responses = await Task.WhenAll(
            PostAsync(client, token, seeded, "too_low"), PostAsync(client, token, seeded, "too_high"));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Equal(
            await responses[0].Content.ReadAsStringAsync(Ct),
            await responses[1].Content.ReadAsStringAsync(Ct));
        await using var db = Factory.CreateDbContext();
        Assert.Equal(1, await db.ScoreChecks.CountAsync(Ct));
    }

    [Fact]
    public async Task Unknown_and_foreign_items_are_404_without_a_call()
    {
        var ai = Ai(first: 8, second: 8);
        var seeded = await SeedAsync(ai);
        using var host = Host(ai);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var (other, otherToken) = await ApiClient.SignedInAsync(
            host, email: $"score-other-{Guid.NewGuid():N}@example.test");

        var responses = new[]
        {
            await PostAsync(other, otherToken, seeded, "too_low"),
            await PostAsync(client, token, seeded with { InterviewId = Guid.NewGuid() }, "too_low"),
            await PostAsync(client, token, seeded with { TurnId = Guid.NewGuid() }, "too_low"),
        };

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.NotFound, response.StatusCode));
        Assert.Single(ai.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("wrong")]
    public async Task A_missing_or_unknown_reason_is_400(string? reason)
    {
        var ai = Ai(first: 8, second: 8);
        var seeded = await SeedAsync(ai);
        using var host = Host(ai);
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await PostAsync(client, token, seeded, reason);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ApiClient.ReadJson(response);
        Assert.True(problem.GetProperty("errors").TryGetProperty("reason", out _));
        Assert.Single(ai.Calls);
    }

    [Theory]
    [InlineData(InterviewStatuses.Active, ReportStatuses.Completed)]
    [InlineData(InterviewStatuses.Ended, ReportStatuses.Pending)]
    [InlineData(InterviewStatuses.Ended, ReportStatuses.Failed)]
    [InlineData(InterviewStatuses.Ended, null)]
    public async Task An_unfinished_report_is_409(string status, string? reportStatus)
    {
        var ai = Ai(first: 8, second: 8);
        var seeded = await SeedAsync(ai, status: status, reportStatus: reportStatus);
        using var host = Host(ai);
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await PostAsync(client, token, seeded, "too_low");

        await AssertUnavailableAsync(response);
        Assert.Single(ai.Calls);
    }

    [Fact]
    public async Task A_turn_without_an_evaluation_is_409()
    {
        var ai = Ai(first: 8, second: 8);
        var seeded = await SeedAsync(ai);
        await using (var db = Factory.CreateDbContext())
        {
            await db.AnswerEvaluations.Where(row => row.TurnId == seeded.TurnId).ExecuteDeleteAsync(Ct);
        }

        using var host = Host(ai);
        var (client, token) = await ApiClient.SignedInAsync(host);

        await AssertUnavailableAsync(await PostAsync(client, token, seeded, "too_low"));
        Assert.Single(ai.Calls);
    }

    [Fact]
    public async Task It_needs_a_signed_in_user_and_the_antiforgery_token()
    {
        var ai = Ai(first: 8, second: 8);
        var seeded = await SeedAsync(ai);
        using var host = Host(ai);
        var (client, token) = await ApiClient.SignedInAsync(host);
        using var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });

        Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync(anonymous, token, seeded, "other")).StatusCode);
        var response = await ApiClient.SendAsync(client, HttpMethod.Post, Path(seeded), null, new { reason = "other" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Single(ai.Calls);
    }

    [Theory]
    [InlineData("consent", HttpStatusCode.Forbidden, "CONSENT_REQUIRED")]
    [InlineData("key", HttpStatusCode.Conflict, "GEMINI_KEY_MISSING")]
    [InlineData("budget", HttpStatusCode.Conflict, "AI_BUDGET_LIMIT_REACHED")]
    [InlineData("provider", HttpStatusCode.BadGateway, "AI_PROVIDER_ERROR")]
    public async Task A_failed_call_stores_nothing(string kind, HttpStatusCode status, string code)
    {
        var ai = Ai(first: 8, second: 8);
        var seeded = await SeedAsync(ai);
        ai.FailByOperation[Operation] = kind switch
        {
            "consent" => new AiConsentRequiredException(),
            "key" => new AiKeyMissingException(),
            "budget" => new AiBudgetLimitReachedException("The monthly AI budget is used up."),
            _ => new AiProviderException(),
        };
        using var host = Host(ai);
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await PostAsync(client, token, seeded, "too_low");

        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        await using var db = Factory.CreateDbContext();
        Assert.False(await db.ScoreChecks.AnyAsync(Ct));
    }

    [Fact]
    public async Task An_unusable_result_stores_nothing()
    {
        var ai = Ai(first: 8, second: 8);
        var seeded = await SeedAsync(ai);
        ai.RespondByOperation[Operation] = _ => new EvaluationModel(
            [new EvaluationDimensionModel("not_in_rubric", "X", 5m, true, "e")], [], [], "better", null);
        using var host = Host(ai);
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await PostAsync(client, token, seeded, "too_low");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("AI_OUTPUT_INVALID", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        await using var db = Factory.CreateDbContext();
        Assert.False(await db.ScoreChecks.AnyAsync(Ct));
    }

    [Fact]
    public async Task The_report_shows_the_check_and_nothing_else_changes()
    {
        var ai = Ai(first: 8, second: 3);
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => Model(8, "first", "intermediate");
        ai.RespondByOperation[Operation] = _ => Model(3, "second", "basic");
        var seeded = await SeedAsync(ai);
        await using (var db = Factory.CreateDbContext())
        {
            Assert.True(await db.SkillAssessments.AnyAsync(row => row.TurnId == seeded.TurnId, Ct));
        }

        using var host = Host(ai);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var before = await SnapshotAsync();
        var report = await ReportEvaluationAsync(client, seeded);
        Assert.Equal(JsonValueKind.Null, report.GetProperty("scoreCheck").ValueKind);
        Assert.False(report.GetProperty("firstCheckOutdated").GetBoolean());

        var created = await (await PostAsync(client, token, seeded, "too_low")).Content.ReadAsStringAsync(Ct);

        report = await ReportEvaluationAsync(client, seeded);
        Assert.Equal(created, report.GetProperty("scoreCheck").GetRawText());
        Assert.False(report.GetProperty("firstCheckOutdated").GetBoolean());
        Assert.Equal(before, await SnapshotAsync());
    }

    [Fact]
    public async Task A_first_check_from_an_older_prompt_is_marked_outdated()
    {
        var ai = Ai(first: 8, second: 8);
        var seeded = await SeedAsync(ai);
        await using (var db = Factory.CreateDbContext())
        {
            await db.AnswerEvaluations.Where(row => row.TurnId == seeded.TurnId)
                .ExecuteUpdateAsync(set => set.SetProperty(row => row.PromptVersion, "old"), Ct);
        }

        using var host = Host(ai);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await (await PostAsync(client, token, seeded, "too_low")).Content.ReadAsStringAsync(Ct);

        Assert.Contains("\"firstCheckOutdated\":true", created, StringComparison.Ordinal);
        Assert.True((await ReportEvaluationAsync(client, seeded)).GetProperty("firstCheckOutdated").GetBoolean());
    }

    [Fact]
    public async Task A_first_check_from_another_model_is_marked_outdated()
    {
        var ai = Ai(first: 8, second: 8);
        var seeded = await SeedAsync(ai);
        ai.ModelId = "test-newer";
        using var host = Host(ai);
        var (client, token) = await ApiClient.SignedInAsync(host);
        await PostAsync(client, token, seeded, "too_low");

        Assert.True((await ReportEvaluationAsync(client, seeded)).GetProperty("firstCheckOutdated").GetBoolean());
    }

    private sealed record Seeded(Guid InterviewId, Guid TurnId);

    private static string Path(Seeded seeded) =>
        $"/api/v1/interviews/{seeded.InterviewId}/turns/{seeded.TurnId}/score-checks";

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string token, Seeded seeded, string? reason) =>
        ApiClient.SendAsync(client, HttpMethod.Post, Path(seeded), token, new { reason });

    private static async Task AssertUnavailableAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("SCORE_CHECK_UNAVAILABLE", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
    }

    private static async Task<JsonElement> ReportEvaluationAsync(HttpClient client, Seeded seeded)
    {
        var response = await client.GetAsync($"/api/v1/interviews/{seeded.InterviewId}/report", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return Assert.Single((await ApiClient.ReadJson(response)).GetProperty("evaluations").EnumerateArray().ToList());
    }

    private async Task<string> SnapshotAsync()
    {
        await using var db = Factory.CreateDbContext();
        return JsonSerializer.Serialize(new object[]
        {
            await db.AnswerEvaluations.AsNoTracking().OrderBy(row => row.Id).ToListAsync(Ct),
            await db.SkillAssessments.AsNoTracking().OrderBy(row => row.Id).ToListAsync(Ct),
            await db.InterviewReports.AsNoTracking().OrderBy(row => row.Id).ToListAsync(Ct),
            await db.Interviews.AsNoTracking().OrderBy(row => row.Id).ToListAsync(Ct),
            await db.PracticeDrills.CountAsync(Ct),
            await db.ScoreEvents.CountAsync(Ct),
        });
    }

    // The same fake answers the first evaluation (the real service) and then the score check.
    private static FakeAiProvider Ai(int first, int second)
    {
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => Model(first, "first");
        ai.RespondByOperation[Operation] = _ => Model(second, "second");
        return ai;
    }

    private static EvaluationModel Model(int score, string label, string proficiency = "intermediate") =>
        new(
            [new EvaluationDimensionModel("technical_accuracy", "Technical Accuracy", score, true, "A claim.")],
            [$"{label} strength"],
            [$"{label} weakness"],
            "a better answer",
            null,
            [new SkillAssessmentModel("async-await", proficiency, "medium", "Explained awaits.")]);

    private WebApplicationFactory<Program> Host(FakeAiProvider ai) =>
        Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());

    private async Task<Seeded> SeedAsync(
        FakeAiProvider ai,
        string status = InterviewStatuses.Ended,
        string? reportStatus = ReportStatuses.Completed,
        string competencyKey = "dotnet.async-concurrency",
        string questionType = "concept",
        bool hint = false)
    {
        Guid interviewId;
        var turnId = Guid.NewGuid();
        await using (var db = Factory.CreateDbContext())
        {
            var interview = await SeedInterviewAsync(db, status, profileKey: "dotnet-backend-engineer");
            interviewId = interview.Id;
            var now = DateTimeOffset.UtcNow;
            db.InterviewTurns.Add(new InterviewTurn
            {
                Id = turnId,
                InterviewId = interview.Id,
                Sequence = 1,
                Question = "A question?",
                Answer = "An answer.",
                CompetencyKey = competencyKey,
                QuestionType = questionType,
                CreatedAt = now,
                AnsweredAt = now,
            });
            if (hint)
            {
                db.InterviewTurnHints.Add(new InterviewTurnHint
                {
                    Id = Guid.NewGuid(),
                    InterviewId = interview.Id,
                    TurnId = turnId,
                    HintId = Guid.NewGuid(),
                    Level = 1,
                    Text = "A saved hint.",
                    PromptVersion = "interview-hint-1",
                    ModelId = "test-economy",
                    CreatedAt = now,
                });
            }

            if (reportStatus is not null)
            {
                db.InterviewReports.Add(new InterviewReport
                {
                    Id = Guid.NewGuid(),
                    InterviewId = interview.Id,
                    Version = 1,
                    Status = reportStatus,
                    Report = reportStatus == ReportStatuses.Completed ? """{"overall":8}""" : null,
                    CreatedAt = now,
                    UpdatedAt = now,
                });
            }

            await db.SaveChangesAsync(Ct);
        }

        using var host = Host(ai);
        using var user = ApiFactory.UserScope(AppDbContext.LegacyOwnerId);
        using var scope = host.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AnswerEvaluationService>()
            .EvaluateAsync(interviewId, turnId, Ct);
        return new Seeded(interviewId, turnId);
    }
}
