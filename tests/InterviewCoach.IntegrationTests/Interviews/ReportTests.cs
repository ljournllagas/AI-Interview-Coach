using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.Progress;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.Interviews;

[Collection("api-interviews")]
public sealed class ReportTests(ApiFactory factory) : InterviewTestBase(factory)
{
    [Fact]
    public async Task Complete_creates_one_completed_report_and_returns_the_report_status()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");

        var response = await PostAsync(client, token, id, "complete");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("completed", body.GetProperty("reportStatus").GetString());
        Assert.True(body.GetProperty("ended").GetBoolean());
        Assert.Equal(JsonValueKind.Object, body.GetProperty("interview").ValueKind);
        Assert.Equal(JsonValueKind.Object, body.GetProperty("latestTurn").ValueKind);

        var rows = await ReportRowsAsync(id);
        var row = Assert.Single(rows);
        Assert.Equal(1, row.Version);
        Assert.Equal(ReportStatuses.Completed, row.Status);
        Assert.Equal("report-4", row.PromptVersion);
        Assert.Equal("test-economy", row.ModelId);
        Assert.NotNull(row.Report);
        Assert.Single(ai.Calls, call => call.OperationId.Contains(":report:1:gen:", StringComparison.Ordinal));

        using var report = JsonDocument.Parse(row.Report!);
        Assert.Equal(8.0m, report.RootElement.GetProperty("overall").GetDecimal());
        Assert.Contains(
            report.RootElement.GetProperty("dimensions").EnumerateArray(),
            dimension => dimension.GetProperty("key").GetString() == "technical_accuracy"
                && dimension.GetProperty("assessed").GetBoolean());
    }

    [Fact]
    public async Task Report_prompt_includes_objective_and_competency_description()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");

        string expectation;
        string description;
        await using (var db = Factory.CreateDbContext())
        {
            var interview = await db.Interviews.AsNoTracking().SingleAsync(row => row.Id == id, Ct);
            var competency = await db.ProfileCompetencies.AsNoTracking()
                .Include(row => row.Competency)
                .SingleAsync(row => row.CareerProfileVersionId == interview.CareerProfileVersionId
                    && row.Competency.CompetencyKey == "dotnet.async-concurrency", Ct);
            expectation = ProfileCompetencyGuidance.ExpectationFor(
                ProfileCompetencyGuidance.ParseLevelExpectations(competency.LevelExpectations),
                interview.StartingLevel);
            description = competency.Competency.Description.Trim();
            Assert.False(string.IsNullOrWhiteSpace(expectation));
            Assert.False(string.IsNullOrWhiteSpace(description));
        }

        var response = await PostAsync(client, token, id, "complete");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var call = Assert.Single(ai.Calls, item => item.OperationId.Contains(":report:", StringComparison.Ordinal));
        Assert.Contains($"  objective: {expectation}", call.UserContent);
        Assert.Contains($"  description: {description}", call.UserContent);
    }

    [Fact]
    public async Task Report_prompt_omits_description_when_competency_description_blank()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");
        string originalDescription;
        await using (var db = Factory.CreateDbContext())
        {
            originalDescription = await db.CareerCompetencies.AsNoTracking()
                .Where(row => row.CompetencyKey == "dotnet.async-concurrency")
                .Select(row => row.Description)
                .SingleAsync(Ct);
        }

        try
        {
            await using (var db = Factory.CreateDbContext())
            {
                await db.CareerCompetencies
                    .Where(row => row.CompetencyKey == "dotnet.async-concurrency")
                    .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.Description, ""), Ct);
            }

            var response = await PostAsync(client, token, id, "complete");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await ApiClient.ReadJson(response);
            Assert.Equal("completed", body.GetProperty("reportStatus").GetString());
            var call = Assert.Single(ai.Calls, item => item.OperationId.Contains(":report:", StringComparison.Ordinal));
            Assert.DoesNotContain(originalDescription, call.UserContent);
            await using var check = Factory.CreateDbContext();
            var row = Assert.Single(await ReportRowsAsync(id));
            Assert.Equal("report-4", row.PromptVersion);
        }
        finally
        {
            await using var db = Factory.CreateDbContext();
            await db.CareerCompetencies
                .Where(row => row.CompetencyKey == "dotnet.async-concurrency")
                .ExecuteUpdateAsync(setters => setters.SetProperty(
                    row => row.Description,
                    originalDescription), Ct);
        }
    }

    [Fact]
    public async Task Complete_twice_is_idempotent_and_returns_the_latest_report_status()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");
        var first = await ApiClient.ReadJson(await PostAsync(client, token, id, "complete"));
        var calls = ai.CallCount;

        var response = await PostAsync(client, token, id, "complete");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal(first.GetProperty("reportStatus").GetString(), body.GetProperty("reportStatus").GetString());
        Assert.Equal(calls, ai.CallCount);
        Assert.Single(await ReportRowsAsync(id));
    }

    [Fact]
    public async Task Concurrent_ended_paths_generate_one_report()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");

        var responses = await Task.WhenAll(
            PostAsync(client, token, id, "complete"),
            PostAsync(client, token, id, "complete"));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Single(await ReportRowsAsync(id));
        Assert.Single(ai.Calls, call => call.OperationId.Contains(":report:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Hard_limit_answer_generates_the_report()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id, activeSeconds: 1799, lastSeenSecondsAgo: 1);
        await SeedTurnAsync(id, 1, "A question?");

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/interviews/{id}/answers",
            token,
            new { answerId = Guid.NewGuid(), text = "The final answer." });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await ApiClient.ReadJson(response)).GetProperty("ended").GetBoolean());
        var row = Assert.Single(await ReportRowsAsync(id));
        Assert.Equal(ReportStatuses.Completed, row.Status);
        Assert.Contains(ai.Calls, call => call.OperationId.Contains(":eval:", StringComparison.Ordinal));
        Assert.Contains(ai.Calls, call => call.OperationId.Contains(":report:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Hard_limit_heartbeat_generates_the_report()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id, activeSeconds: 1799, lastSeenSecondsAgo: 1);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");

        var response = await PostAsync(client, token, id, "heartbeat");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await ApiClient.ReadJson(response)).GetProperty("ended").GetBoolean());
        Assert.Equal(ReportStatuses.Completed, Assert.Single(await ReportRowsAsync(id)).Status);
        Assert.Single(ai.Calls, call => call.OperationId.Contains(":report:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Report_failure_returns_failed_200()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        ai.FailByOperation[FakeAiProvider.Operations.Report] = new AiProviderException();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");

        var response = await PostAsync(client, token, id, "complete");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("failed", (await ApiClient.ReadJson(response)).GetProperty("reportStatus").GetString());
        var row = Assert.Single(await ReportRowsAsync(id));
        Assert.Equal(ReportStatuses.Failed, row.Status);
        Assert.Null(row.Report);
    }

    [Fact]
    public async Task Evaluate_route_returns_turn_and_answer_errors()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);
        var unanswered = await SeedTurnAsync(id, 1, "A question?");

        var unknownInterview = await EvaluateAsync(client, token, Guid.NewGuid(), unanswered);
        var unknownTurn = await EvaluateAsync(client, token, id, Guid.NewGuid());
        var notAnswered = await EvaluateAsync(client, token, id, unanswered);

        Assert.Equal(HttpStatusCode.NotFound, unknownInterview.StatusCode);
        Assert.Equal("INTERVIEW_NOT_FOUND", (await ApiClient.ReadJson(unknownInterview)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.NotFound, unknownTurn.StatusCode);
        Assert.Equal("TURN_NOT_FOUND", (await ApiClient.ReadJson(unknownTurn)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.Conflict, notAnswered.StatusCode);
        var body = await ApiClient.ReadJson(notAnswered);
        Assert.Equal("TURN_NOT_ANSWERED", body.GetProperty("code").GetString());
        Assert.Equal("Answer the turn first.", body.GetProperty("detail").GetString());
        Assert.Equal(0, ai.CallCount);
    }

    [Fact]
    public async Task Evaluate_route_hides_scores_while_open_and_returns_them_after_ended()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);
        var turnId = await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");

        var active = await ApiClient.ReadJson(await EvaluateAsync(client, token, id, turnId));

        Assert.Equal("recorded", active.GetProperty("status").GetString());
        Assert.False(active.TryGetProperty("evaluation", out _));

        await SetStatusAsync(id, InterviewStatuses.Ended);
        var ended = await ApiClient.ReadJson(await EvaluateAsync(client, token, id, turnId));

        Assert.Equal("recorded", ended.GetProperty("status").GetString());
        var evaluation = ended.GetProperty("evaluation");
        Assert.Equal(turnId, evaluation.GetProperty("turnId").GetGuid());
        Assert.Equal("dotnet.async-concurrency", evaluation.GetProperty("competencyKey").GetString());
        Assert.Equal(8, evaluation.GetProperty("dimensions")[0].GetProperty("score").GetInt32());
    }

    [Fact]
    public async Task Evaluate_route_returns_403_when_consent_is_required()
    {
        var ai = new FakeAiProvider();
        ai.FailByOperation[FakeAiProvider.Operations.Eval] = new AiConsentRequiredException();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);
        var turnId = await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");

        var response = await EvaluateAsync(client, token, id, turnId);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("CONSENT_REQUIRED", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        await using var db = Factory.CreateDbContext();
        Assert.False(await db.AnswerEvaluations.AnyAsync(row => row.TurnId == turnId, Ct));
    }

    [Fact]
    public async Task An_evaluation_failure_leaves_the_answer_and_no_row()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        ai.FailByOperation[FakeAiProvider.Operations.Eval] = new AiOutputInvalidException();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);
        var turnId = await SeedTurnAsync(id, 1, "A question?");

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/interviews/{id}/answers",
            token,
            new { answerId = Guid.NewGuid(), text = "An answer." });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("An answer.", (await ReadTurnAsync(turnId)).Answer);
        await using var db = Factory.CreateDbContext();
        Assert.False(await db.AnswerEvaluations.AnyAsync(row => row.TurnId == turnId, Ct));
    }

    [Fact]
    public async Task The_opening_turn_has_no_evaluation()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Opening question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);

        await PostAsync(client, token, id, "start");

        await using var db = Factory.CreateDbContext();
        Assert.False(await db.AnswerEvaluations.AnyAsync(row => row.InterviewId == id, Ct));
    }

    [Fact]
    public async Task Retry_creates_version_one_when_ended_with_no_report_row()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetStatusAsync(id, InterviewStatuses.Ended);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");

        var response = await PostAsync(client, token, id, "report/retry");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal(1, body.GetProperty("version").GetInt32());
        Assert.Equal(ReportStatuses.Completed, body.GetProperty("status").GetString());
        Assert.Single(await ReportRowsAsync(id));
    }

    [Fact]
    public async Task Retry_after_a_failed_report_creates_the_next_version()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        ai.FailByOperation[FakeAiProvider.Operations.Report] = new AiProviderException();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");
        await PostAsync(client, token, id, "complete");
        ai.FailByOperation.Remove(FakeAiProvider.Operations.Report);

        var response = await PostAsync(client, token, id, "report/retry");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal(2, body.GetProperty("version").GetInt32());
        Assert.Equal(ReportStatuses.Completed, body.GetProperty("status").GetString());
        var rows = await ReportRowsAsync(id);
        Assert.Equal(ReportStatuses.Failed, rows.Single(row => row.Version == 1).Status);
        Assert.Equal(ReportStatuses.Completed, rows.Single(row => row.Version == 2).Status);
    }

    [Fact]
    public async Task Retry_of_a_fresh_pending_report_is_409()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetStatusAsync(id, InterviewStatuses.Ended);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");
        await InsertReportAsync(id, 1, ReportStatuses.Pending, DateTimeOffset.UtcNow);

        var response = await PostAsync(client, token, id, "report/retry");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("REPORT_NOT_FAILED", body.GetProperty("code").GetString());
        Assert.Equal("This report can't be retried yet.", body.GetProperty("detail").GetString());
        Assert.Single(await ReportRowsAsync(id));
    }

    [Fact]
    public async Task Retry_of_a_stale_pending_report_marks_it_failed_and_creates_a_new_version()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetStatusAsync(id, InterviewStatuses.Ended);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");
        await InsertReportAsync(id, 1, ReportStatuses.Pending, DateTimeOffset.UtcNow.AddMinutes(-5));

        var response = await PostAsync(client, token, id, "report/retry");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, (await ApiClient.ReadJson(response)).GetProperty("version").GetInt32());
        var rows = await ReportRowsAsync(id);
        Assert.Equal(ReportStatuses.Failed, rows.Single(row => row.Version == 1).Status);
        Assert.Equal(ReportStatuses.Completed, rows.Single(row => row.Version == 2).Status);
    }

    [Fact]
    public async Task Retry_of_a_failed_no_answer_report_is_409()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await PostAsync(client, token, id, "complete");
        Assert.Equal(0, ai.CallCount);

        var response = await PostAsync(client, token, id, "report/retry");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("REPORT_NOT_FAILED", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        Assert.Single(await ReportRowsAsync(id));
    }

    [Fact]
    public async Task Report_is_404_while_the_interview_is_open()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");
        await InsertReportAsync(id, 1, ReportStatuses.Completed, DateTimeOffset.UtcNow);

        var open = await client.GetAsync($"/api/v1/interviews/{id}/report", Ct);
        var unknown = await client.GetAsync($"/api/v1/interviews/{Guid.NewGuid()}/report", Ct);

        Assert.Equal(HttpStatusCode.NotFound, open.StatusCode);
        Assert.Equal("REPORT_NOT_FOUND", (await ApiClient.ReadJson(open)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal("INTERVIEW_NOT_FOUND", (await ApiClient.ReadJson(unknown)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Report_read_returns_the_report_and_ordered_evaluations()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetStatusAsync(id, InterviewStatuses.Ended);
        var first = await SeedTurnAsync(id, 1, "First question?", answer: "First answer.");
        var second = await SeedTurnAsync(id, 2, "Second question?", answer: "Second answer.", competencyKey: "dotnet.csharp-type-system");
        await InsertEvaluationAsync(id, first, "Better first.");
        await InsertEvaluationAsync(id, second, "Better second.");
        await InsertReportAsync(id, 1, ReportStatuses.Completed, DateTimeOffset.UtcNow, Json("1"));

        var body = await ApiClient.ReadJson(await client.GetAsync($"/api/v1/interviews/{id}/report", Ct));

        Assert.Equal(1, body.GetProperty("version").GetInt32());
        Assert.Equal(ReportStatuses.Completed, body.GetProperty("status").GetString());
        Assert.Equal(7.0m, body.GetProperty("report").GetProperty("overall").GetDecimal());
        var evaluations = body.GetProperty("evaluations").EnumerateArray().ToList();
        Assert.Equal(new[] { 1, 2 }, evaluations.Select(item => item.GetProperty("sequence").GetInt32()));
        Assert.Equal("First question?", evaluations[0].GetProperty("question").GetString());
        Assert.Equal("Better first.", evaluations[0].GetProperty("improvedAnswer").GetString());
        Assert.Equal(8, evaluations[0].GetProperty("dimensions")[0].GetProperty("score").GetInt32());

        var transcript = await ApiClient.ReadJson(
            await client.GetAsync($"/api/v1/interviews/{id}/transcript", Ct));
        var turn = transcript.GetProperty("turns")[0];
        Assert.False(turn.TryGetProperty("evaluation", out _));
        Assert.False(turn.TryGetProperty("score", out _));
        Assert.False(turn.TryGetProperty("directive", out _));
    }

    [Fact]
    public async Task Report_evaluations_flag_hinted_turns_only()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetStatusAsync(id, InterviewStatuses.Ended);
        var first = await SeedTurnAsync(id, 1, "First question?", answer: "First answer.");
        var second = await SeedTurnAsync(
            id,
            2,
            "Second question?",
            answer: "Second answer.",
            competencyKey: "dotnet.csharp-type-system");
        await InsertEvaluationAsync(id, first, "Better first.");
        await InsertEvaluationAsync(id, second, "Better second.");
        await InsertHintAsync(id, first, 1, "Hint for first.");
        await InsertReportAsync(id, 1, ReportStatuses.Completed, DateTimeOffset.UtcNow, Json("1"));

        var body = await ApiClient.ReadJson(await client.GetAsync($"/api/v1/interviews/{id}/report", Ct));

        var evaluations = body.GetProperty("evaluations").EnumerateArray().ToList();
        Assert.Equal(new[] { 1, 2 }, evaluations.Select(item => item.GetProperty("sequence").GetInt32()));
        Assert.True(evaluations[0].GetProperty("isHinted").GetBoolean());
        Assert.False(evaluations[1].GetProperty("isHinted").GetBoolean());
    }

    [Fact]
    public async Task Ai_assessed_target_stores_the_model_assessed_level()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        ai.RespondByOperation[FakeAiProvider.Operations.Report] = _ => new ReportModel(
            7m,
            InterviewTargetLevels.Senior,
            [
                new ReportDimensionModel(
                    "technical_accuracy", null, 8m, true, 0.35m, "Evidence from the transcript."),
            ],
            [],
            [],
            "Practice more.",
            null);
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token, targetLevel: InterviewTargetLevels.AiAssessed);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");

        await PostAsync(client, token, id, "complete");

        var row = Assert.Single(await ReportRowsAsync(id));
        Assert.Equal(ReportStatuses.Completed, row.Status);
        Assert.Equal(InterviewTargetLevels.Senior, row.AssessedLevel);
    }

    [Fact]
    public async Task Learning_mode_evaluation_is_stored()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token, mode: InterviewModes.Learning);
        await SetActiveAsync(id);
        var turnId = await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");

        var response = await EvaluateAsync(client, token, id, turnId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = Factory.CreateDbContext();
        Assert.True(await db.AnswerEvaluations.AnyAsync(row => row.TurnId == turnId, Ct));
    }

    [Fact]
    public async Task Report_reconciles_the_reservation_after_the_call()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage(), recordLedger: true);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");

        await PostAsync(client, token, id, "complete");

        await using var db = Factory.CreateDbContext();
        var reservation = await db.AiUsageLedger.AsNoTracking()
            .SingleAsync(entry => entry.OperationId == $"interview:{id}:reservation", Ct);
        Assert.Equal("reconciled", reservation.ReservationStatus);
        Assert.Equal(39.55m, reservation.ActualCostPhp);
    }

    [Fact]
    public async Task Cancelled_report_generation_fails_the_report_and_reconciles_the_reservation()
    {
        var ai = new FakeAiProvider
        {
            RespondByOperation =
            {
                [FakeAiProvider.Operations.Report] = _ => throw new OperationCanceledException(),
            },
        };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");

        var response = await PostAsync(client, token, id, "complete");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("failed", (await ApiClient.ReadJson(response)).GetProperty("reportStatus").GetString());
        Assert.Equal(ReportStatuses.Failed, Assert.Single(await ReportRowsAsync(id)).Status);
        await using var db = Factory.CreateDbContext();
        Assert.Equal(
            "reconciled",
            await db.AiUsageLedger.AsNoTracking()
                .Where(entry => entry.OperationId == $"interview:{id}:reservation")
                .Select(entry => entry.ReservationStatus)
                .SingleAsync(Ct));
    }

    [Fact]
    public async Task Unexpected_report_generation_failure_still_reconciles_the_reservation()
    {
        var ai = new FakeAiProvider
        {
            RespondByOperation =
            {
                [FakeAiProvider.Operations.Report] = _ => throw new InvalidOperationException("boom"),
            },
        };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");

        var response = await PostAsync(client, token, id, "complete");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ReportStatuses.Failed, Assert.Single(await ReportRowsAsync(id)).Status);
        await using var db = Factory.CreateDbContext();
        Assert.Equal(
            "reconciled",
            await db.AiUsageLedger.AsNoTracking()
                .Where(entry => entry.OperationId == $"interview:{id}:reservation")
                .Select(entry => entry.ReservationStatus)
                .SingleAsync(Ct));
    }

    [Fact]
    public async Task Cancelling_the_complete_request_still_finishes_the_report_row()
    {
        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var ai = new FakeAiProvider
        {
            BeforeOperation = async operation =>
            {
                if (operation == FakeAiProvider.Operations.Report)
                {
                    entered.TrySetResult(true);
                    await release.Task;
                }
            },
        };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");

        using var cancelled = new CancellationTokenSource();
        using var request = new HttpRequestMessage(
            HttpMethod.Post, $"/api/v1/interviews/{id}/complete");
        request.Headers.Add("X-CSRF-TOKEN", token);
        var completion = client.SendAsync(request, cancelled.Token);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), Ct);

        // The user closes the tab while the report model call is still running.
        await cancelled.CancelAsync();
        release.TrySetResult(true);
        try
        {
            await completion;
        }
        catch (Exception exception) when (exception is OperationCanceledException or HttpRequestException)
        {
            // The browser is gone; the server-side generation is what the assertions cover.
        }

        var deadline = DateTimeOffset.UtcNow.AddSeconds(15);
        IReadOnlyList<InterviewReport> rows = [];
        while (DateTimeOffset.UtcNow < deadline)
        {
            rows = await ReportRowsAsync(id);
            if (rows.Count > 0 && rows[0].Status != ReportStatuses.Pending)
            {
                break;
            }

            await Task.Delay(50, Ct);
        }

        Assert.NotEqual(ReportStatuses.Pending, Assert.Single(rows).Status);
    }

    [Fact]
    public async Task Report_retries_at_the_cap()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetStatusAsync(id, InterviewStatuses.Ended);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");
        await InsertReportAsync(id, 1, ReportStatuses.Failed, DateTimeOffset.UtcNow);
        await using (var db = Factory.CreateDbContext())
        {
            await InsertLedgerRowAsync(db, Guid.NewGuid(), "at-cap", 1200m, DateTimeOffset.UtcNow);
        }

        var response = await PostAsync(client, token, id, "report/retry");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ReportStatuses.Completed, (await ApiClient.ReadJson(response)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Retry_generates_a_report_after_ended_with_a_reserved_row()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage(), recordLedger: true);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetStatusAsync(id, InterviewStatuses.Ended);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");

        var response = await PostAsync(client, token, id, "report/retry");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = Factory.CreateDbContext();
        Assert.Equal(
            "reconciled",
            await db.AiUsageLedger.AsNoTracking()
                .Where(entry => entry.OperationId == $"interview:{id}:reservation")
                .Select(entry => entry.ReservationStatus)
                .SingleAsync(Ct));
    }

    [Fact]
    public async Task Late_superseded_pending_report_write_is_discarded()
    {
        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var ai = new FakeAiProvider
        {
            BeforeOperation = async operation =>
            {
                if (operation == FakeAiProvider.Operations.Report)
                {
                    entered.TrySetResult(true);
                    await release.Task;
                }
            },
        };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetStatusAsync(id, InterviewStatuses.Ended);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");

        InterviewReport returned;
        using (var scope = host.Services.CreateScope())
        {
            using var user = InterviewCoach.IntegrationTests.Infrastructure.ApiFactory.UserScope(InterviewCoach.Infrastructure.Persistence.AppDbContext.LegacyOwnerId);
            var service = scope.ServiceProvider.GetRequiredService<ReportService>();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var interview = await db.Interviews.SingleAsync(row => row.Id == id, Ct);
            var generation = Task.Run(() => service.GenerateAsync(interview, Ct), Ct);
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), Ct);
            await InsertReportAsync(id, 2, ReportStatuses.Completed, DateTimeOffset.UtcNow, Json("2"));
            release.TrySetResult(true);
            returned = await generation;
        }

        Assert.Equal(2, returned.Version);
        Assert.Equal(ReportStatuses.Completed, returned.Status);
        var rows = await ReportRowsAsync(id);
        Assert.Equal(ReportStatuses.Pending, rows.Single(row => row.Version == 1).Status);
        Assert.Equal(ReportStatuses.Completed, rows.Single(row => row.Version == 2).Status);
    }

    [Fact]
    public async Task Late_superseded_pending_report_write_discards_non_empty_recommendations()
    {
        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var ai = new FakeAiProvider
        {
            BeforeOperation = async operation =>
            {
                if (operation == FakeAiProvider.Operations.Report)
                {
                    entered.TrySetResult(true);
                    await release.Task;
                }
            },
        };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        var (competencyKey, skillKey) = await PlannedCompetencyAndSkillAsync(id);
        var title = $"Late superseded {Guid.NewGuid():N}";
        ai.RespondByOperation[FakeAiProvider.Operations.Report] = _ => ReportWithRecommendation(
            competencyKey,
            skillKey,
            title,
            "Superseded activity",
            "Superseded rationale");
        await SetStatusAsync(id, InterviewStatuses.Ended);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");

        InterviewReport returned;
        using (var scope = host.Services.CreateScope())
        {
            using var user = InterviewCoach.IntegrationTests.Infrastructure.ApiFactory.UserScope(InterviewCoach.Infrastructure.Persistence.AppDbContext.LegacyOwnerId);
            var service = scope.ServiceProvider.GetRequiredService<ReportService>();
            var scopeDb = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var interview = await scopeDb.Interviews.SingleAsync(row => row.Id == id, Ct);
            var generation = Task.Run(() => service.GenerateAsync(interview, Ct), Ct);
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), Ct);
            await InsertReportAsync(id, 2, ReportStatuses.Completed, DateTimeOffset.UtcNow, Json("2"));
            release.TrySetResult(true);
            returned = await generation;
        }

        Assert.Equal(2, returned.Version);
        Assert.Equal(ReportStatuses.Completed, returned.Status);
        var rows = await ReportRowsAsync(id);
        Assert.Equal(ReportStatuses.Pending, rows.Single(row => row.Version == 1).Status);
        Assert.Equal(ReportStatuses.Completed, rows.Single(row => row.Version == 2).Status);
        await using var db = Factory.CreateDbContext();
        Assert.False(await db.LearningRecommendations.AnyAsync(row => row.Title == title, Ct));
        Assert.False(await db.LearningRecommendationSources.AnyAsync(row => row.InterviewId == id, Ct));
    }

    [Fact]
    public async Task Rubric_snapshot_survives_new_publication()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");

        Guid newerVersionId = Guid.Empty;
        var publishedVersion = 0;
        try
        {
            await using (var db = Factory.CreateDbContext())
            {
                var profile = await db.CareerProfiles.SingleAsync(
                    row => row.ProfileKey == "dotnet-backend-engineer", Ct);
                publishedVersion = profile.CurrentVersionNumber!.Value;
                var current = await db.CareerProfileVersions.SingleAsync(
                    row => row.CareerProfileId == profile.Id && row.VersionNumber == publishedVersion, Ct);
                newerVersionId = Guid.NewGuid();
                var rubric = JsonNode.Parse(current.RubricDefinition)!;
                rubric["dimensions"]![0]!["displayName"] = "Changed Accuracy";
                db.CareerProfileVersions.Add(new CareerProfileVersion
                {
                    Id = newerVersionId,
                    CareerProfileId = profile.Id,
                    VersionNumber = publishedVersion + 1,
                    Status = "published",
                    DisplayName = current.DisplayName,
                    Description = current.Description,
                    QuestionBlueprint = current.QuestionBlueprint,
                    RubricDefinition = rubric.ToJsonString(),
                    RubricVersion = current.RubricVersion,
                    CodingCapabilities = current.CodingCapabilities,
                    ContentHash = "test-newer",
                    PublishedAt = DateTimeOffset.UtcNow,
                    CreatedAt = DateTimeOffset.UtcNow,
                });
                profile.CurrentVersionNumber = publishedVersion + 1;
                await db.SaveChangesAsync(Ct);
            }

            await PostAsync(client, token, id, "complete");
        }
        finally
        {
            await using var db = Factory.CreateDbContext();
            var profile = await db.CareerProfiles.SingleAsync(
                row => row.ProfileKey == "dotnet-backend-engineer", Ct);
            profile.CurrentVersionNumber = publishedVersion;
            var newer = await db.CareerProfileVersions.FindAsync([newerVersionId], Ct);
            if (newer is not null)
            {
                db.CareerProfileVersions.Remove(newer);
            }

            await db.SaveChangesAsync(Ct);
        }

        var row = Assert.Single(await ReportRowsAsync(id));
        using var report = JsonDocument.Parse(row.Report!);
        Assert.Contains(
            report.RootElement.GetProperty("dimensions").EnumerateArray(),
            dimension => dimension.GetProperty("displayName").GetString() == "Technical Accuracy");
        Assert.DoesNotContain(
            report.RootElement.GetProperty("dimensions").EnumerateArray(),
            dimension => dimension.GetProperty("displayName").GetString() == "Changed Accuracy");
    }

    [Fact]
    public async Task Report_routes_require_a_session_and_mutations_need_the_csrf_token()
    {
        using var host = Factory.WithConfig();
        var id = await CreateAsyncWithoutAiAsync();
        using (var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
        }))
        {
            Assert.Equal(
                HttpStatusCode.Unauthorized,
                (await anonymous.GetAsync($"/api/v1/interviews/{id}/report", Ct)).StatusCode);
        }

        var (client, _) = await ApiClient.SignedInAsync(host);
        var retry = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/interviews/{id}/report/retry", null, null);
        var evaluate = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/interviews/{id}/turns/{Guid.NewGuid()}/evaluate",
            null,
            null);

        Assert.Equal(HttpStatusCode.BadRequest, retry.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, evaluate.StatusCode);
    }

    [Fact]
    public async Task Complete_persists_normalized_recommendations_and_sources()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        var (competencyKey, skillKey) = await PlannedCompetencyAndSkillAsync(id);
        var title = $"Practice async flows {Guid.NewGuid():N}";
        ai.RespondByOperation[FakeAiProvider.Operations.Report] = _ => ReportWithRecommendation(
            competencyKey,
            skillKey,
            $"  {title}  ",
            "  Write an async pipeline.  ",
            "  Missed cancellation.  ");
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");

        var response = await PostAsync(client, token, id, "complete");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("completed", (await ApiClient.ReadJson(response)).GetProperty("reportStatus").GetString());
        await using var db = Factory.CreateDbContext();
        var reportRow = Assert.Single(await ReportRowsAsync(id));
        Assert.Equal(ReportStatuses.Completed, reportRow.Status);
        using (var report = JsonDocument.Parse(reportRow.Report!))
        {
            var stored = Assert.Single(report.RootElement.GetProperty("recommendations").EnumerateArray());
            Assert.Equal(competencyKey, stored.GetProperty("competencyKey").GetString());
            Assert.Equal(skillKey, stored.GetProperty("skillKey").GetString());
            Assert.Equal(title, stored.GetProperty("title").GetString());
            Assert.Equal("Write an async pipeline.", stored.GetProperty("activity").GetString());
            Assert.Equal("Missed cancellation.", stored.GetProperty("rationale").GetString());
        }

        var recommendation = await db.LearningRecommendations.AsNoTracking()
            .SingleAsync(row => row.Title == title, Ct);
        var interview = await db.Interviews.AsNoTracking().SingleAsync(row => row.Id == id, Ct);
        var skillId = await db.SkillCatalog.AsNoTracking()
            .Where(skill => skill.SkillKey == skillKey)
            .Select(skill => skill.Id)
            .SingleAsync(Ct);
        Assert.Equal(interview.CareerProfileId, recommendation.CareerProfileId);
        Assert.Equal(competencyKey, recommendation.CompetencyKey);
        Assert.Equal(skillId, recommendation.SkillId);
        Assert.Equal(64, recommendation.DedupeKey.Length);
        Assert.Equal(recommendation.DedupeKey.ToLowerInvariant(), recommendation.DedupeKey);
        Assert.Equal(
            LearningRecommendationWriter.DedupeKey(
                new ReportRecommendationView(competencyKey, skillKey, title, "Write an async pipeline.", "Missed cancellation.")),
            recommendation.DedupeKey);
        Assert.Equal("Write an async pipeline.", recommendation.Activity);
        Assert.Equal("Missed cancellation.", recommendation.Rationale);
        Assert.Equal(1, recommendation.RecurrenceCount);
        Assert.Equal("active", recommendation.Status);
        Assert.Equal(id, recommendation.SourceInterviewId);
        Assert.Equal(id, recommendation.LastSourceInterviewId);
        Assert.Null(recommendation.CompletedAt);
        var source = await db.LearningRecommendationSources.AsNoTracking()
            .SingleAsync(row => row.RecommendationId == recommendation.Id, Ct);
        Assert.Equal(id, source.InterviewId);
        Assert.Equal(recommendation.CreatedAt, source.CreatedAt);
    }

    [Fact]
    public async Task Failed_reports_write_no_recommendations()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        ai.FailByOperation[FakeAiProvider.Operations.Report] = new AiProviderException();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");

        var response = await PostAsync(client, token, id, "complete");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("failed", (await ApiClient.ReadJson(response)).GetProperty("reportStatus").GetString());
        Assert.Equal(ReportStatuses.Failed, Assert.Single(await ReportRowsAsync(id)).Status);
        await using var db = Factory.CreateDbContext();
        Assert.False(await db.LearningRecommendations.AnyAsync(row => row.SourceInterviewId == id, Ct));
        Assert.False(await db.LearningRecommendationSources.AnyAsync(row => row.InterviewId == id, Ct));
    }

    [Fact]
    public async Task Recommendation_materialization_failure_rolls_back_report_completion_and_is_retryable()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        var (competencyKey, skillKey) = await PlannedCompetencyAndSkillAsync(id);
        var title = $"Materialization failure {Guid.NewGuid():N}";
        ai.RespondByOperation[FakeAiProvider.Operations.Report] = _ => ReportWithRecommendation(
            competencyKey,
            skillKey,
            title,
            "Activity",
            "Rationale");
        await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");

        try
        {
            await using (var db = Factory.CreateDbContext())
            {
                var sql = """
                    CREATE OR REPLACE FUNCTION test_fail_recommendation_sources_fn() RETURNS trigger AS $$
                    BEGIN
                        RAISE EXCEPTION 'test recommendation materialization failure';
                    END;
                    $$ LANGUAGE plpgsql;
                    DROP TRIGGER IF EXISTS test_fail_recommendation_sources ON learning_recommendation_sources;
                    CREATE TRIGGER test_fail_recommendation_sources
                        BEFORE INSERT ON learning_recommendation_sources
                        FOR EACH ROW WHEN (NEW.interview_id = 'INTERVIEW_ID'::uuid)
                        EXECUTE FUNCTION test_fail_recommendation_sources_fn();
                    """.Replace("INTERVIEW_ID", id.ToString());
                await db.Database.ExecuteSqlRawAsync(sql, Ct);
            }

            var response = await PostAsync(client, token, id, "complete");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("failed", (await ApiClient.ReadJson(response)).GetProperty("reportStatus").GetString());
            var failed = Assert.Single(await ReportRowsAsync(id));
            Assert.Equal(ReportStatuses.Failed, failed.Status);
            Assert.Null(failed.Report);
            await using (var db = Factory.CreateDbContext())
            {
                Assert.False(await db.LearningRecommendations.AnyAsync(row => row.Title == title, Ct));
                Assert.False(await db.LearningRecommendationSources.AnyAsync(row => row.InterviewId == id, Ct));
            }
        }
        finally
        {
            await using var cleanup = Factory.CreateDbContext();
            await cleanup.Database.ExecuteSqlRawAsync(
                """
                DROP TRIGGER IF EXISTS test_fail_recommendation_sources ON learning_recommendation_sources;
                DROP FUNCTION IF EXISTS test_fail_recommendation_sources_fn();
                """,
                Ct);
        }

        var retry = await PostAsync(client, token, id, "report/retry");

        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        var retryBody = await ApiClient.ReadJson(retry);
        Assert.Equal(2, retryBody.GetProperty("version").GetInt32());
        Assert.Equal(ReportStatuses.Completed, retryBody.GetProperty("status").GetString());
        var rows = await ReportRowsAsync(id);
        Assert.Equal(ReportStatuses.Failed, rows.Single(row => row.Version == 1).Status);
        Assert.Equal(ReportStatuses.Completed, rows.Single(row => row.Version == 2).Status);
        await using var check = Factory.CreateDbContext();
        var recommendation = await check.LearningRecommendations.AsNoTracking()
            .SingleAsync(row => row.Title == title, Ct);
        Assert.Equal(id, recommendation.SourceInterviewId);
    }

    [Fact]
    public async Task Inactive_skills_are_not_mapped_in_reports_or_recommendation_materialization()
    {
        Guid skillId;
        await using (var db = Factory.CreateDbContext())
        {
            var skill = await db.SkillCatalog.SingleAsync(row => row.SkillKey == "async-await", Ct);
            skillId = skill.Id;
            skill.Status = "merged";
            await db.SaveChangesAsync(Ct);
        }

        try
        {
            var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
            using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
            var (client, token) = await ApiClient.SignedInAsync(host);
            var id = await CreateAsync(client, token);
            var (competencyKey, _) = await PlannedCompetencyAndSkillAsync(id);
            var title = $"Inactive skill report {Guid.NewGuid():N}";
            ai.RespondByOperation[FakeAiProvider.Operations.Report] = _ => ReportWithRecommendation(
                competencyKey,
                "async-await",
                title,
                "Activity",
                "Rationale");
            await SeedTurnAsync(id, 1, "A question?", answer: "An answer.");

            var response = await PostAsync(client, token, id, "complete");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("completed", (await ApiClient.ReadJson(response)).GetProperty("reportStatus").GetString());
            var reportRow = Assert.Single(await ReportRowsAsync(id));
            using (var report = JsonDocument.Parse(reportRow.Report!))
            {
                var stored = Assert.Single(report.RootElement.GetProperty("recommendations").EnumerateArray());
                Assert.Equal(JsonValueKind.Null, stored.GetProperty("skillKey").ValueKind);
            }

            var directTitle = $"Inactive skill direct {Guid.NewGuid():N}";
            await using (var db = Factory.CreateDbContext())
            {
                var recommendation = await db.LearningRecommendations.AsNoTracking()
                    .SingleAsync(row => row.Title == title, Ct);
                Assert.Null(recommendation.SkillId);
                var writer = new LearningRecommendationWriter(db);
                var interview = await SeedInterviewAsync(db, InterviewStatuses.Ended, profileKey: "dotnet-backend-engineer");
                await using var transaction = await db.Database.BeginTransactionAsync(Ct);
                await writer.RecordAsync(
                    interview,
                    [new ReportRecommendationView(competencyKey, "async-await", directTitle, "Activity", "Rationale")],
                    DateTimeOffset.UtcNow,
                    Ct);
                await transaction.CommitAsync(Ct);
            }

            await using var check = Factory.CreateDbContext();
            var direct = await check.LearningRecommendations.AsNoTracking()
                .SingleAsync(row => row.Title == directTitle, Ct);
            Assert.Null(direct.SkillId);
        }
        finally
        {
            await using var db = Factory.CreateDbContext();
            var skill = await db.SkillCatalog.SingleAsync(row => row.Id == skillId, Ct);
            skill.Status = "active";
            await db.SaveChangesAsync(Ct);
        }
    }

    [Fact]
    public async Task Recommendation_write_is_idempotent_for_the_same_interview_and_reactivates_completed_rows()
    {
        await using var db = Factory.CreateDbContext();
        var writer = new LearningRecommendationWriter(db);
        var firstInterview = await SeedInterviewAsync(db, InterviewStatuses.Ended, profileKey: "dotnet-backend-engineer");
        var secondInterview = await SeedInterviewAsync(db, InterviewStatuses.Ended, profileKey: "dotnet-backend-engineer");
        var thirdInterview = await SeedInterviewAsync(db, InterviewStatuses.Ended, profileKey: "dotnet-backend-engineer");
        var competencyKey = "dotnet.async-concurrency";
        var skillKey = "async-await";
        var title = $"Recurring async practice {Guid.NewGuid():N}";
        var first = new ReportRecommendationView(competencyKey, skillKey, title, "First activity", "First rationale");
        var t1 = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        var t2 = t1.AddMinutes(5);
        var t3 = t1.AddMinutes(10);
        var t4 = t1.AddMinutes(15);
        var t5 = t1.AddMinutes(20);
        var t6 = t1.AddMinutes(30);

        await using (var transaction = await db.Database.BeginTransactionAsync(Ct))
        {
            await writer.RecordAsync(firstInterview, [first], t1, Ct);
            await transaction.CommitAsync(Ct);
        }

        await using (var retry = await db.Database.BeginTransactionAsync(Ct))
        {
            await writer.RecordAsync(
                firstInterview,
                [first with { Activity = "Retry must not change this", Rationale = "Retry rationale" }],
                t2,
                Ct);
            await retry.CommitAsync(Ct);
        }

        var recommendation = await db.LearningRecommendations.AsNoTracking().SingleAsync(row => row.Title == title, Ct);
        Assert.Equal(1, recommendation.RecurrenceCount);
        Assert.Equal("First activity", recommendation.Activity);
        Assert.Equal(t1, recommendation.UpdatedAt);
        Assert.Equal(firstInterview.Id, recommendation.SourceInterviewId);
        Assert.Equal(firstInterview.Id, recommendation.LastSourceInterviewId);
        Assert.Equal(
            1,
            await db.LearningRecommendationSources.CountAsync(row => row.RecommendationId == recommendation.Id, Ct));

        await using (var second = await db.Database.BeginTransactionAsync(Ct))
        {
            await writer.RecordAsync(
                secondInterview,
                [first with { Activity = "Second activity", Rationale = "Second rationale" }],
                t3,
                Ct);
            await second.CommitAsync(Ct);
        }

        recommendation = await db.LearningRecommendations.AsNoTracking().SingleAsync(row => row.Id == recommendation.Id, Ct);
        Assert.Equal(2, recommendation.RecurrenceCount);
        Assert.Equal("Second activity", recommendation.Activity);
        Assert.Equal(t3, recommendation.UpdatedAt);
        Assert.Equal(firstInterview.Id, recommendation.SourceInterviewId);
        Assert.Equal(secondInterview.Id, recommendation.LastSourceInterviewId);

        // Returning to an interview that already materialized this gap is a complete no-op.
        await using (var third = await db.Database.BeginTransactionAsync(Ct))
        {
            await writer.RecordAsync(
                firstInterview,
                [first with { Activity = "Return must not change this", Rationale = "Return rationale" }],
                t4,
                Ct);
            await third.CommitAsync(Ct);
        }

        recommendation = await db.LearningRecommendations.AsNoTracking().SingleAsync(row => row.Id == recommendation.Id, Ct);
        Assert.Equal(2, recommendation.RecurrenceCount);
        Assert.Equal("Second activity", recommendation.Activity);
        Assert.Equal(t3, recommendation.UpdatedAt);
        Assert.Equal(secondInterview.Id, recommendation.LastSourceInterviewId);

        await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE learning_recommendations
            SET status = 'completed', completed_at = {t5}, updated_at = {t5}
            WHERE id = {recommendation.Id}
            """,
            Ct);
        await using (var fourth = await db.Database.BeginTransactionAsync(Ct))
        {
            await writer.RecordAsync(
                thirdInterview,
                [first with { Activity = "Reactivated activity", Rationale = "Reactivated rationale" }],
                t6,
                Ct);
            await fourth.CommitAsync(Ct);
        }

        recommendation = await db.LearningRecommendations.AsNoTracking().SingleAsync(row => row.Id == recommendation.Id, Ct);
        Assert.Equal(3, recommendation.RecurrenceCount);
        Assert.Equal("active", recommendation.Status);
        Assert.Null(recommendation.CompletedAt);
        Assert.Equal("Reactivated activity", recommendation.Activity);
        Assert.Equal("Reactivated rationale", recommendation.Rationale);
        Assert.Equal(t6, recommendation.UpdatedAt);
        Assert.Equal(firstInterview.Id, recommendation.SourceInterviewId);
        Assert.Equal(thirdInterview.Id, recommendation.LastSourceInterviewId);
        Assert.Equal(
            3,
            await db.LearningRecommendationSources.CountAsync(row => row.RecommendationId == recommendation.Id, Ct));
    }

    private async Task<(string CompetencyKey, string SkillKey)> PlannedCompetencyAndSkillAsync(Guid interviewId)
    {
        await using var db = Factory.CreateDbContext();
        var interview = await db.Interviews.AsNoTracking().SingleAsync(row => row.Id == interviewId, Ct);
        using var plan = JsonDocument.Parse(interview.Plan);
        var competencyKey = plan.RootElement.GetProperty("competencies")[0].GetProperty("key").GetString()!;
        var skillKey = await (
            from profileCompetency in db.ProfileCompetencies.AsNoTracking()
            join mapping in db.ProfileCompetencySkills.AsNoTracking()
                on profileCompetency.Id equals mapping.ProfileCompetencyId
            join skill in db.SkillCatalog.AsNoTracking()
                on mapping.SkillId equals skill.Id
            where profileCompetency.CareerProfileVersionId == interview.CareerProfileVersionId
                && profileCompetency.Competency.CompetencyKey == competencyKey
            orderby skill.SkillKey
            select skill.SkillKey).FirstAsync(Ct);
        return (competencyKey, skillKey);
    }

    private static ReportModel ReportWithRecommendation(
        string competencyKey,
        string? skillKey,
        string title,
        string activity,
        string rationale) =>
        new(
            7m,
            InterviewTargetLevels.Mid,
            [
                new ReportDimensionModel(
                    "technical_accuracy",
                    "Technical Accuracy",
                    8m,
                    true,
                    0.35m,
                    "Evidence from the transcript."),
            ],
            ["A strength."],
            ["A weakness."],
            "Practice more.",
            null,
            [new ReportRecommendationModel(competencyKey, skillKey, title, activity, rationale)]);

    private static async Task<HttpResponseMessage> EvaluateAsync(
        HttpClient client,
        string token,
        Guid interviewId,
        Guid turnId) =>
        await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/interviews/{interviewId}/turns/{turnId}/evaluate", token, null);

    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string token,
        Guid id,
        string action) =>
        await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/{action}", token, null);

    private async Task<Guid> CreateAsync(
        HttpClient client,
        string token,
        string targetLevel = InterviewTargetLevels.Mid,
        string mode = InterviewModes.Interview) =>
        (await ApiClient.ReadJson(
            await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                "/api/v1/interviews",
                token,
                new
                {
                    careerProfileKey = "dotnet-backend-engineer",
                    targetLevel,
                    mode,
                    channel = InterviewChannels.Text,
                })))
        .GetProperty("interview").GetProperty("id").GetGuid();

    private async Task<Guid> CreateAsyncWithoutAiAsync()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        return await CreateAsync(client, token);
    }

    private async Task<Guid> SeedTurnAsync(
        Guid interviewId,
        int sequence,
        string question,
        string? answer = null,
        string competencyKey = "dotnet.async-concurrency")
    {
        await using var db = Factory.CreateDbContext();
        var now = DateTimeOffset.UtcNow;
        var turn = new InterviewTurn
        {
            Id = Guid.NewGuid(),
            InterviewId = interviewId,
            Sequence = sequence,
            Question = question,
            Answer = answer,
            CompetencyKey = competencyKey,
            QuestionType = "concept",
            CreatedAt = now,
            AnsweredAt = answer is null ? null : now,
        };
        db.InterviewTurns.Add(turn);
        await db.SaveChangesAsync(Ct);
        return turn.Id;
    }

    private async Task<InterviewTurn> ReadTurnAsync(Guid id)
    {
        await using var db = Factory.CreateDbContext();
        return await db.InterviewTurns.AsNoTracking().SingleAsync(turn => turn.Id == id, Ct);
    }

    private const string StoredStar =
        """{"situation":{"rating":"clear","evidence":"Late release."},"task":{"rating":"clear","evidence":"Mine."},"action":{"rating":"weak","evidence":""},"result":{"rating":"missing","evidence":""},"ownership":"own","measurableResult":false,"completeness":2.5}""";

    [Fact]
    public async Task Report_evaluations_return_the_star_and_it_changes_no_score()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);

        async Task<(JsonElement Body, string Scores)> ReportAsync(string? star)
        {
            var id = await CreateAsync(client, token);
            var theme = await SeedTurnAsync(
                id, 1, "Tell me about a conflict.", answer: "An example.", competencyKey: "behavioral.conflict");
            var technical = await SeedTurnAsync(id, 2, "A question?", answer: "An answer.");
            await InsertEvaluationAsync(id, theme, "Better.", star);
            await InsertEvaluationAsync(id, technical, "Better.");
            await PostAsync(client, token, id, "complete");
            var body = await ApiClient.ReadJson(await client.GetAsync($"/api/v1/interviews/{id}/report", Ct));
            var report = body.GetProperty("report");
            return (body, report.GetProperty("overall").GetRawText() + report.GetProperty("dimensions").GetRawText());
        }

        var with = await ReportAsync(StoredStar);
        var without = await ReportAsync(null);

        var evaluations = with.Body.GetProperty("evaluations");
        Assert.Equal(2.5m, evaluations[0].GetProperty("star").GetProperty("completeness").GetDecimal());
        Assert.Equal("clear", evaluations[0].GetProperty("star").GetProperty("situation").GetProperty("rating").GetString());
        Assert.Equal(JsonValueKind.Null, evaluations[1].GetProperty("star").ValueKind);
        Assert.Equal(JsonValueKind.Null, without.Body.GetProperty("evaluations")[0].GetProperty("star").ValueKind);
        Assert.Equal(without.Scores, with.Scores);
    }

    private async Task SetActiveAsync(
        Guid id,
        int activeSeconds = 0,
        int lastSeenSecondsAgo = 0)
    {
        var now = DateTimeOffset.UtcNow;
        await using var db = Factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE interviews
            SET status = {InterviewStatuses.Active}, active_seconds = {activeSeconds},
                last_seen_at = {now.AddSeconds(-lastSeenSecondsAgo)}, last_checkpoint_at = {now},
                started_at = {now}
            WHERE id = {id}
            """,
            Ct);
    }

    private async Task SetStatusAsync(Guid id, string status)
    {
        await using var db = Factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"UPDATE interviews SET status = {status} WHERE id = {id}", Ct);
    }

    private async Task InsertReportAsync(
        Guid interviewId,
        int version,
        string status,
        DateTimeOffset createdAt,
        string? report = null)
    {
        await using var db = Factory.CreateDbContext();
        db.InterviewReports.Add(new InterviewReport
        {
            Id = Guid.NewGuid(),
            InterviewId = interviewId,
            Version = version,
            Status = status,
            Report = report,
            CoveragePartial = false,
            AssessedLevel = status == ReportStatuses.Completed ? InterviewTargetLevels.Mid : null,
            ModelId = "test-economy",
            PromptVersion = "report-1",
            CreatedAt = createdAt,
            UpdatedAt = createdAt,
        });
        await db.SaveChangesAsync(Ct);
    }

    private async Task InsertEvaluationAsync(
        Guid interviewId,
        Guid turnId,
        string improvedAnswer,
        string? star = null)
    {
        await using var db = Factory.CreateDbContext();
        var now = DateTimeOffset.UtcNow;
        db.AnswerEvaluations.Add(new AnswerEvaluation
        {
            Id = Guid.NewGuid(),
            InterviewId = interviewId,
            TurnId = turnId,
            JudgedLevel = InterviewTargetLevels.Mid,
            RubricVersion = "1",
            Scores = JsonSerializer.Serialize(new
            {
                dimensions = new[]
                {
                    new
                    {
                        key = "technical_accuracy",
                        displayName = "Technical Accuracy",
                        score = 8,
                        assessed = true,
                        evidence = "Evidence.",
                    },
                },
                strengths = Array.Empty<string>(),
                weaknesses = Array.Empty<string>(),
                improvedAnswer,
                star = star is null ? (JsonElement?)null : JsonDocument.Parse(star).RootElement,
            }),
            Directive = """{"type":"none"}""",
            ModelId = "test-economy",
            PromptVersion = "answer-eval-1",
            CreatedAt = now,
            UpdatedAt = now,
        });
        await db.SaveChangesAsync(Ct);
    }

    private async Task InsertHintAsync(Guid interviewId, Guid turnId, int level, string text)
    {
        await using var db = Factory.CreateDbContext();
        db.InterviewTurnHints.Add(new InterviewTurnHint
        {
            Id = Guid.NewGuid(),
            InterviewId = interviewId,
            TurnId = turnId,
            HintId = Guid.NewGuid(),
            Level = level,
            Text = text,
            PromptVersion = "interview-hint-1",
            ModelId = "test-economy",
            CreatedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync(Ct);
    }

    private async Task<IReadOnlyList<InterviewReport>> ReportRowsAsync(Guid interviewId)
    {
        await using var db = Factory.CreateDbContext();
        return await db.InterviewReports.AsNoTracking()
            .Where(row => row.InterviewId == interviewId)
            .OrderBy(row => row.Version)
            .ToListAsync(Ct);
    }

    private static string Json(string marker) =>
        $$"""
        {"overall":7.0,"assessedLevel":"mid","dimensions":[],"strengths":[],"weaknesses":[],
         "improvedAnswers":[],"recommendedPractice":"Practice.","coverage":{"coveredCompetencies":[],
         "missedCompetencies":[]},"marker":"{{marker}}"}
        """;

    private static TurnModel Question(string question) => new(question, false, "concept");
}
