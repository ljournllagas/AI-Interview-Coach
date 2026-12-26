using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Infrastructure.DesignProblems;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Interviews;

public sealed class DesignRoundTurnTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private const string Rejected =
        "Your previous question was rejected. Ask one question of at most 2,000 characters.";

    // The model's follow-up flag and question type are ignored.
    private readonly FakeAiProvider ai = new() { Respond = _ => new TurnModel("Next question?", true, "nonsense") };

    private WebApplicationFactory<Program> Host() =>
        Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage())
            .WithWebHostBuilder(builder => builder.UseSetting("Features:DraftDesignProblems", "true"));

    [Fact]
    public async Task A_round_walks_the_stages_and_ends_after_the_fourth_summary_answer()
    {
        using var host = Host();
        var (client, token, id) = await StartedAsync(host);
        // Past the failure stage's end time, so each answer moves exactly one stage until summary.
        await SetActiveSecondsAsync(id, 2300);

        var answerIds = Enumerable.Range(0, 8).Select(_ => Guid.NewGuid()).ToList();
        var envelope = default(JsonElement);
        for (var index = 0; index < answerIds.Count; index++)
        {
            envelope = await AnswerAsync(client, token, id, answerIds[index], $"Answer number {index + 1}.");
            if (index == 2)
            {
                var calls = TurnCalls().Count;
                var replay = await AnswerAsync(client, token, id, answerIds[index], "Ignored.");
                Assert.Equal(
                    envelope.GetProperty("latestTurn").GetProperty("id").GetGuid(),
                    replay.GetProperty("latestTurn").GetProperty("id").GetGuid());
                Assert.Equal("failure", replay.GetProperty("latestTurn").GetProperty("stage").GetString());
                Assert.Equal(calls, TurnCalls().Count);
            }
        }

        Assert.True(envelope.GetProperty("ended").GetBoolean());
        var again = await AnswerAsync(client, token, id, answerIds[^1], "Ignored.");
        Assert.True(again.GetProperty("ended").GetBoolean());

        await using var db = Factory.CreateDbContext();
        var turns = await db.InterviewTurns.AsNoTracking()
            .Where(turn => turn.InterviewId == id).OrderBy(turn => turn.Sequence).ToListAsync(Ct);
        Assert.Equal(
            ["requirements", "high_level", "deep_dive", "failure", "summary", "summary", "summary", "summary"],
            turns.Select(turn => turn.DesignStage));
        var interview = await db.Interviews.AsNoTracking().SingleAsync(row => row.Id == id, Ct);
        using var plan = JsonDocument.Parse(interview.Plan);
        var problem = DesignProblemCatalog.Find(plan.RootElement.GetProperty("designProblemId").GetString())!;
        var support = problem.SupportCompetencyKeys;
        Assert.Equal(
            [
                problem.LeadCompetencyKey, problem.LeadCompetencyKey, support[0], support[1 % support.Count],
                .. Enumerable.Repeat(problem.LeadCompetencyKey, 4),
            ],
            turns.Select(turn => turn.CompetencyKey));
        Assert.Equal(
            [false, false, false, false, false, true, true, true], turns.Select(turn => turn.IsFollowUp));
        Assert.All(turns, turn => Assert.Equal("scenarioDesign", turn.QuestionType));

        // One call a turn: no retry for the unknown type, and none after the last answer.
        var requests = TurnCalls();
        Assert.Equal(7, requests.Count);
        Assert.All(requests, request =>
        {
            Assert.Equal(InterviewPrompts.DesignSystemInstruction, request.SystemInstruction);
            Assert.Contains(problem.Constraints[0], request.UserContent);
        });
        Assert.Contains("Ask for the main parts of the design", requests[0].UserContent);
        Assert.Contains("Answer number 1.", requests[0].UserContent);
        Assert.Contains("Ask for the main trade-offs", requests[^1].UserContent);
        Assert.Contains("Answer number 7.", requests[^1].UserContent);
    }

    [Fact]
    public async Task A_rejected_question_is_retried_once_and_a_second_failure_saves_only_the_answer()
    {
        using var host = Host();
        var (client, token, id) = await StartedAsync(host);
        var questions = new Queue<string>(["  ", "Good question?", "", new string('q', 2001)]);
        ai.RespondByOperation["turn"] = _ =>
            new TurnModel(questions.TryDequeue(out var question) ? question : "Later question?", false, "");

        var first = await AnswerAsync(client, token, id, Guid.NewGuid(), "The first answer.");

        Assert.Equal("Good question?", first.GetProperty("latestTurn").GetProperty("question").GetString());
        Assert.Equal(2, TurnCalls().Count);
        Assert.EndsWith(Rejected, TurnCalls()[1].UserContent);
        Assert.Contains(":fix:", TurnCalls()[1].OperationId);

        var answerId = Guid.NewGuid();
        var failed = await PostAnswerAsync(client, token, id, answerId, "The second answer.");

        Assert.Equal(HttpStatusCode.BadGateway, failed.StatusCode);
        Assert.Equal(4, TurnCalls().Count);

        var replay = await AnswerAsync(client, token, id, answerId, "The second answer.");

        Assert.Equal("Later question?", replay.GetProperty("latestTurn").GetProperty("question").GetString());
        Assert.Equal(3, replay.GetProperty("latestTurn").GetProperty("sequence").GetInt32());
        Assert.Equal("requirements", replay.GetProperty("latestTurn").GetProperty("stage").GetString());
    }

    [Fact]
    public async Task Pause_and_resume_keep_the_stage()
    {
        using var host = Host();
        var (client, token, id) = await StartedAsync(host);
        await SetActiveSecondsAsync(id, 400);
        await AnswerAsync(client, token, id, Guid.NewGuid(), "The first answer.");

        foreach (var action in new[] { "pause", "resume" })
        {
            var response = await ApiClient.SendAsync(
                client, HttpMethod.Post, $"/api/v1/interviews/{id}/{action}", token, null);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var next = await AnswerAsync(client, token, id, Guid.NewGuid(), "The second answer.");

        Assert.Equal("high_level", next.GetProperty("latestTurn").GetProperty("stage").GetString());
    }

    [Fact]
    public async Task The_evaluation_its_retry_a_drill_and_a_second_check_get_the_design_context()
    {
        ai.Respond = Answering;
        ai.RespondByOperation["score-check"] = Answering;
        ai.FailByOperation[FakeAiProvider.Operations.Eval] = new InterviewCoach.Application.Ai.AiProviderException();
        using var host = Host();
        var (client, token, id) = await StartedAsync(host);
        await AnswerAsync(client, token, id, Guid.NewGuid(), "The first answer.");
        Guid turnId;
        await using (var db = Factory.CreateDbContext())
        {
            turnId = await db.InterviewTurns.Where(turn => turn.InterviewId == id && turn.Sequence == 1)
                .Select(turn => turn.Id).SingleAsync(Ct);
        }

        ai.FailByOperation.Clear();
        await OkAsync(client, token, $"/api/v1/interviews/{id}/turns/{turnId}/evaluate", null);
        Assert.Equal(2, EvaluationCalls().Count);

        await OkAsync(client, token, $"/api/v1/interviews/{id}/complete", null);
        await OkAsync(client, token, $"/api/v1/interviews/{id}/turns/{turnId}/score-checks", new { reason = "too_low" });
        Assert.Equal(3, EvaluationCalls().Count);

        var drill = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/interviews/{id}/turns/{turnId}/practice-drills", token, null);
        Assert.Equal(HttpStatusCode.Created, drill.StatusCode);
        var created = await ApiClient.ReadJson(drill);
        var drillId = created.GetProperty("id").GetGuid();
        // The drill page shows the title and goal of the problem, never its constraints.
        var design = created.GetProperty("design");
        Assert.False(string.IsNullOrWhiteSpace(design.GetProperty("title").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(design.GetProperty("goal").GetString()));
        Assert.Equal(["title", "goal"], design.EnumerateObject().Select(property => property.Name));
        await OkAsync(
            client, token, $"/api/v1/practice-drills/{drillId}/answers",
            new { answerId = Guid.NewGuid().ToString(), text = "A new answer." });

        Assert.Equal(4, EvaluationCalls().Count);
        Assert.All(EvaluationCalls(), call =>
        {
            Assert.Contains("Design stage: requirements", call.UserContent);
            Assert.Contains("Judge the answer for this stage of the design.", call.UserContent);
        });
    }

    [Fact]
    public async Task A_learning_mode_hint_gets_the_design_context()
    {
        ai.RespondByOperation["hint"] = _ => new HintModel("Name the main parts.");
        using var host = Host();
        var (client, token, id) = await StartedAsync(host, "learning");
        Guid turnId;
        await using (var db = Factory.CreateDbContext())
        {
            turnId = await db.InterviewTurns.Where(turn => turn.InterviewId == id)
                .Select(turn => turn.Id).SingleAsync(Ct);
        }

        await OkAsync(client, token, $"/api/v1/interviews/{id}/turns/{turnId}/hints", new { hintId = Guid.NewGuid() });

        var call = Assert.Single(ai.Calls);
        Assert.Contains("Design stage: requirements", call.UserContent);
        Assert.Contains("Judge the answer for this stage of the design.", call.UserContent);
    }

    private static object Answering(InterviewCoach.Application.Ai.StructuredRequest request) =>
        request.SystemInstruction == EvaluationPrompts.SystemInstruction
            ? new EvaluationModel(
                [new EvaluationDimensionModel("technical_accuracy", null, 8m, true, "Evidence.")],
                [], [], "A better answer.", null, [])
            : new TurnModel("Next question?", false, "");

    private List<InterviewCoach.Application.Ai.StructuredRequest> EvaluationCalls() =>
        ai.Calls.Where(call => call.SystemInstruction == EvaluationPrompts.SystemInstruction).ToList();

    private static async Task OkAsync(HttpClient client, string token, string path, object? body)
    {
        var response = await ApiClient.SendAsync(client, HttpMethod.Post, path, token, body);
        Assert.True(response.IsSuccessStatusCode, $"{path}: {(int)response.StatusCode}");
    }

    private List<InterviewCoach.Application.Ai.StructuredRequest> TurnCalls() =>
        ai.Calls.Where(call => call.OperationId.Contains(":turn:", StringComparison.Ordinal)).ToList();

    private static async Task<(HttpClient Client, string Token, Guid Id)> StartedAsync(
        WebApplicationFactory<Program> host, string mode = "interview")
    {
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/interviews", token, new
        {
            careerProfileKey = "dotnet-backend-engineer",
            targetLevel = "senior",
            mode,
            channel = "text",
            format = "design_round",
        });
        var id = (await ApiClient.ReadJson(created)).GetProperty("interview").GetProperty("id").GetGuid();
        var started = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/interviews/{id}/start", token, null);
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        return (client, token, id);
    }

    private async Task SetActiveSecondsAsync(Guid id, int seconds)
    {
        await using var db = Factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"UPDATE interviews SET active_seconds = {seconds} WHERE id = {id}", Ct);
    }

    private static Task<HttpResponseMessage> PostAnswerAsync(
        HttpClient client, string token, Guid id, Guid answerId, string text) =>
        ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/interviews/{id}/answers", token, new { answerId, text });

    private static async Task<JsonElement> AnswerAsync(
        HttpClient client, string token, Guid id, Guid answerId, string text)
    {
        var response = await PostAnswerAsync(client, token, id, answerId, text);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }
}
