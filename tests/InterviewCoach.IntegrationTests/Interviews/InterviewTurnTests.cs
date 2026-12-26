using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Interviews;

[Collection("api-interviews")]
public sealed class InterviewTurnTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly InterviewPlanner Planner = new();

    [Fact]
    public async Task Start_activates_with_the_highest_weight_opening_turn()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Opening question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        var expected = await HighestWeightCompetencyAsync(id);

        var response = await PostAsync(client, token, id, "start");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        var interview = body.GetProperty("interview");
        Assert.Equal(InterviewStatuses.Active, interview.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.String, interview.GetProperty("startedAt").ValueKind);
        Assert.False(body.GetProperty("ended").GetBoolean());
        var turn = body.GetProperty("latestTurn");
        Assert.Equal(expected, turn.GetProperty("competencyKey").GetString());
        Assert.Equal(1, turn.GetProperty("sequence").GetInt32());
        Assert.False(turn.GetProperty("isFollowUp").GetBoolean());
        Assert.Equal(1, ai.CallCount);

        var row = await ReadInterviewAsync(id);
        Assert.NotNull(row.LastSeenAt);
        Assert.Equal(row.LastSeenAt, row.LastCheckpointAt);
        Assert.Equal(1, await CountTurnsAsync(id));
    }

    [Fact]
    public async Task Start_on_an_active_interview_makes_no_provider_call()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Opening question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await PostAsync(client, token, id, "start");
        var firstTurn = (await ApiClient.ReadJson(await PostAsync(client, token, id, "start")))
            .GetProperty("latestTurn")
            .GetProperty("id")
            .GetGuid();
        var calls = ai.CallCount;

        var response = await PostAsync(client, token, id, "start");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(calls, ai.CallCount);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal(firstTurn, body.GetProperty("latestTurn").GetProperty("id").GetGuid());
        Assert.Equal(1, await CountTurnsAsync(id));
    }

    [Fact]
    public async Task Two_concurrent_starts_persist_one_opening_turn()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Opening question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);

        var responses = await Task.WhenAll(
            PostAsync(client, token, id, "start"),
            PostAsync(client, token, id, "start"));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        var turnIds = new List<Guid>();
        foreach (var response in responses)
        {
            var body = await ApiClient.ReadJson(response);
            Assert.Equal(InterviewStatuses.Active, body.GetProperty("interview").GetProperty("status").GetString());
            turnIds.Add(body.GetProperty("latestTurn").GetProperty("id").GetGuid());
        }

        Assert.Single(turnIds.Distinct());
        Assert.Equal(1, await CountTurnsAsync(id));
    }

    [Fact]
    public async Task Failed_start_records_the_attempt_and_writes_no_turn()
    {
        var ai = new FakeAiProvider { Fail = new InterviewCoach.Application.Ai.AiProviderException() };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage(), recordLedger: true);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsyncWithoutAiAsync();

        var response = await PostAsync(client, token, id, "start");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal(0, await CountTurnsAsync(id));
        Assert.Equal(InterviewStatuses.Ready, (await ReadInterviewAsync(id)).Status);

        await using var db = Factory.CreateDbContext();
        Assert.True(await db.AiUsageLedger.AnyAsync(
            entry => entry.OperationId.StartsWith($"interview:{id}:turn:1:gen:"), Ct));
    }

    [Fact]
    public async Task Opening_invalid_type_is_corrected_then_falls_back()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Opening question?", type: "not-a-type") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        var fallback = await FirstQuestionTypeAsync(id);

        var response = await PostAsync(client, token, id, "start");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, ai.CallCount);
        var turn = (await ApiClient.ReadJson(response)).GetProperty("latestTurn");
        Assert.Equal(fallback, turn.GetProperty("questionType").GetString());
    }

    [Fact]
    public async Task Opening_follow_up_is_persisted_as_primary()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Opening question?", isFollowUp: true) };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);

        var response = await PostAsync(client, token, id, "start");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, ai.CallCount);
        Assert.False(
            (await ApiClient.ReadJson(response)).GetProperty("latestTurn").GetProperty("isFollowUp").GetBoolean());
    }

    [Fact]
    public async Task Opening_invalid_question_returns_502_and_writes_no_turn()
    {
        var ai = new FakeAiProvider { Respond = _ => Question(string.Empty) };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);

        var response = await PostAsync(client, token, id, "start");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("AI_OUTPUT_INVALID", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        Assert.Equal(2, ai.CallCount);
        Assert.Equal(0, await CountTurnsAsync(id));
        Assert.Equal(InterviewStatuses.Ready, (await ReadInterviewAsync(id)).Status);
    }

    [Fact]
    public async Task An_answer_fills_the_newest_unanswered_turn()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        var competency = await HighestWeightCompetencyAsync(id);
        await SetActiveAsync(id);
        var filled = await SeedTurnAsync(id, 2, "Second question?", competency);
        await SeedTurnAsync(id, 1, "First question?", competency, answer: "First answer.");

        var response = await AnswerAsync(client, token, id, Guid.NewGuid(), "The second answer.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var row = await ReadTurnAsync(filled);
        Assert.Equal("The second answer.", row.Answer);
        Assert.NotNull(row.AnsweredAt);
    }

    [Fact]
    public async Task An_answer_with_no_unanswered_turn_is_409()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);

        var response = await AnswerAsync(client, token, id, Guid.NewGuid(), "An answer.");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("There is no question to answer.", (await ApiClient.ReadJson(response)).GetProperty("detail").GetString());
        Assert.Equal(0, ai.CallCount);
    }

    [Fact]
    public async Task Answer_on_a_stale_active_interview_is_rejected()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id, lastSeenSecondsAgo: 300);
        await SeedTurnAsync(id, 1, "First question?", await HighestWeightCompetencyAsync(id));

        var response = await AnswerAsync(client, token, id, Guid.NewGuid(), "An answer.");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("This interview isn't active.", (await ApiClient.ReadJson(response)).GetProperty("detail").GetString());
        Assert.Equal(InterviewStatuses.Interrupted, (await ReadInterviewAsync(id)).Status);
    }

    [Fact]
    public async Task Heartbeat_and_answer_each_add_their_gap_once()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);
        await SeedTurnAsync(id, 1, "First question?", await HighestWeightCompetencyAsync(id));

        await SetLastSeenAsync(id, secondsAgo: 20);
        var heartbeat = await PostAsync(client, token, id, "heartbeat");
        Assert.Equal(HttpStatusCode.NoContent, heartbeat.StatusCode);
        Assert.Equal(20, (await ReadInterviewAsync(id)).ActiveSeconds);

        await SetLastSeenAsync(id, secondsAgo: 20);
        await AnswerAsync(client, token, id, Guid.NewGuid(), "An answer.");

        Assert.Equal(40, (await ReadInterviewAsync(id)).ActiveSeconds);
    }

    [Fact]
    public async Task Provider_failure_leaves_the_answer_saved_and_transcript_exposes_answerId()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);
        var turnId = await SeedTurnAsync(id, 1, "First question?", await HighestWeightCompetencyAsync(id));
        var answerId = Guid.NewGuid();
        ai.Fail = new InterviewCoach.Application.Ai.AiProviderException();

        var response = await AnswerAsync(client, token, id, answerId, "Stored answer.");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("Stored answer.", (await ReadTurnAsync(turnId)).Answer);

        var transcript = await GetTranscriptAsync(client, id);
        var turns = transcript.GetProperty("turns").EnumerateArray().ToList();
        Assert.Single(turns);
        Assert.Equal(answerId, turns[0].GetProperty("answerId").GetGuid());
    }

    [Fact]
    public async Task Replay_after_reload_generates_the_next_turn_once()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Recovered question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);
        await SeedTurnAsync(id, 1, "First question?", await HighestWeightCompetencyAsync(id));
        var answerId = Guid.NewGuid();
        ai.Fail = new InterviewCoach.Application.Ai.AiProviderException();
        await AnswerAsync(client, token, id, answerId, "Stored answer.");
        ai.Fail = null;
        var calls = ai.CallCount;
        var exposed = (await GetTranscriptAsync(client, id))
            .GetProperty("turns")[0].GetProperty("answerId").GetGuid();

        var response = await AnswerAsync(client, token, id, exposed, text: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(calls + 1, ai.CallCount);
        Assert.Equal(2, await CountTurnsAsync(id));
    }

    [Fact]
    public async Task Replay_is_idempotent_before_and_after_end_and_ignores_text()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);
        var first = await SeedTurnAsync(id, 1, "First question?", await HighestWeightCompetencyAsync(id));
        var answerId = Guid.NewGuid();
        await AnswerAsync(client, token, id, answerId, "Original answer.");
        var calls = ai.CallCount;

        var replay = await AnswerAsync(client, token, id, answerId, "Different text.");

        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(calls, ai.CallCount);
        Assert.Equal("Original answer.", (await ReadTurnAsync(first)).Answer);
        var replayBody = await ApiClient.ReadJson(replay);
        Assert.Equal(2, replayBody.GetProperty("latestTurn").GetProperty("sequence").GetInt32());

        await PostAsync(client, token, id, "complete");
        calls = ai.CallCount;
        var afterEnd = await AnswerAsync(client, token, id, answerId, text: null);

        Assert.Equal(HttpStatusCode.OK, afterEnd.StatusCode);
        Assert.True((await ApiClient.ReadJson(afterEnd)).GetProperty("ended").GetBoolean());
        Assert.Equal(calls, ai.CallCount);
    }

    [Fact]
    public async Task Replay_does_not_generate_when_paused_or_unreserved()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);
        await SeedTurnAsync(id, 1, "First question?", await HighestWeightCompetencyAsync(id));
        var answerId = Guid.NewGuid();
        ai.Fail = new InterviewCoach.Application.Ai.AiProviderException();
        await AnswerAsync(client, token, id, answerId, "Stored answer.");
        ai.Fail = null;
        await PostAsync(client, token, id, "pause");
        var calls = ai.CallCount;

        var paused = await AnswerAsync(client, token, id, answerId, text: null);
        Assert.Equal(HttpStatusCode.OK, paused.StatusCode);
        Assert.Equal(InterviewStatuses.Paused, (await ApiClient.ReadJson(paused)).GetProperty("interview").GetProperty("status").GetString());
        Assert.Equal(calls, ai.CallCount);
        Assert.Equal(1, await CountTurnsAsync(id));

        await SetActiveAsync(id);
        await ReleaseReservationAsync(id);
        var unreserved = await AnswerAsync(client, token, id, answerId, text: null);
        Assert.Equal(HttpStatusCode.OK, unreserved.StatusCode);
        Assert.Equal(calls, ai.CallCount);
        Assert.Equal(1, await CountTurnsAsync(id));
    }

    [Fact]
    public async Task An_answer_on_a_non_active_interview_returns_its_409_detail()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var ready = await CreateAsync(client, token);

        var response = await AnswerAsync(client, token, ready, Guid.NewGuid(), "An answer.");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("This interview isn't active.", (await ApiClient.ReadJson(response)).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task An_answer_without_an_answer_id_is_400()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/interviews/{id}/answers", token, new { text = "An answer." });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(
            "Provide an answer id.",
            (await ApiClient.ReadJson(response)).GetProperty("errors").GetProperty("answerId")
                .EnumerateArray().Select(item => item.GetString()!));
    }

    [Fact]
    public async Task An_answer_with_too_much_text_is_400()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);
        await SeedTurnAsync(id, 1, "First question?", await HighestWeightCompetencyAsync(id));

        var response = await AnswerAsync(client, token, id, Guid.NewGuid(), new string('x', 20_001));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(
            "Write between 1 and 20,000 characters.",
            (await ApiClient.ReadJson(response)).GetProperty("errors").GetProperty("text")
                .EnumerateArray().Select(item => item.GetString()!));
    }

    [Fact]
    public async Task An_answer_at_the_hard_limit_is_committed_then_the_interview_ends()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id, activeSeconds: 1799, lastSeenSecondsAgo: 1);
        var turnId = await SeedTurnAsync(id, 1, "First question?", await HighestWeightCompetencyAsync(id));

        var response = await AnswerAsync(client, token, id, Guid.NewGuid(), "The final answer.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.True(body.GetProperty("ended").GetBoolean());
        Assert.Equal(InterviewStatuses.Ended, body.GetProperty("interview").GetProperty("status").GetString());
        Assert.Equal("The final answer.", (await ReadTurnAsync(turnId)).Answer);
        Assert.Equal(1800, (await ReadInterviewAsync(id)).ActiveSeconds);
        Assert.Equal(2, ai.CallCount);
        Assert.Contains(ai.Calls, call => call.OperationId.Contains(":eval:", StringComparison.Ordinal));
        Assert.Contains(ai.Calls, call => call.OperationId.Contains(":report:", StringComparison.Ordinal));
        await using var db = Factory.CreateDbContext();
        Assert.True(await db.AnswerEvaluations.AnyAsync(row => row.TurnId == turnId, Ct));
        Assert.True(await db.InterviewReports.AnyAsync(row => row.InterviewId == id, Ct));
        Assert.Equal("reconciled", await ReservationStatusAsync(id));
    }

    [Fact]
    public async Task An_answer_evaluates_the_turn_in_its_own_scope()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);
        var turnId = await SeedTurnAsync(id, 1, "First question?", await HighestWeightCompetencyAsync(id));

        var response = await AnswerAsync(client, token, id, Guid.NewGuid(), "An answer.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, ai.CallCount);
        await using var db = Factory.CreateDbContext();
        Assert.True(await db.AnswerEvaluations.AnyAsync(row => row.TurnId == turnId, Ct));
    }

    [Fact]
    public async Task A_replay_never_starts_an_evaluation()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);
        await SeedTurnAsync(id, 1, "First question?", await HighestWeightCompetencyAsync(id));
        var answerId = Guid.NewGuid();
        ai.Fail = new InterviewCoach.Application.Ai.AiProviderException();
        await AnswerAsync(client, token, id, answerId, "Stored answer.");
        ai.Fail = null;
        var evaluations = EvalCallCount(ai);

        var replay = await AnswerAsync(client, token, id, answerId, text: null);

        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(evaluations, EvalCallCount(ai));
        await using var db = Factory.CreateDbContext();
        Assert.False(await db.AnswerEvaluations.AnyAsync(row => row.InterviewId == id, Ct));
    }

    [Fact]
    public async Task A_topic_directive_from_turn_one_reaches_turn_three_only()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);
        await SetPlanAsync(id, DirectivePlan());
        var first = await SeedTurnAsync(id, 1, "First question?", "a");

        await AnswerAsync(client, token, id, Guid.NewGuid(), "The first answer.");
        Assert.DoesNotContain("Directive:", TurnPrompt(ai, 2));

        await SeedEvaluationAsync(
            id, first, new EvaluationDirectiveModel(EvaluationDirectiveTypes.Topic, "c", "a private note"));

        var response = await AnswerAsync(client, token, id, Guid.NewGuid(), "The second answer.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            "c",
            (await ApiClient.ReadJson(response)).GetProperty("latestTurn").GetProperty("competencyKey").GetString());
        var third = TurnPrompt(ai, 3);
        Assert.Contains("Directive: topic for c.", third);
        Assert.DoesNotContain("a private note", third);
    }

    [Fact]
    public async Task A_difficulty_directive_shifts_the_next_question_band_one_step()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);
        await SetPlanAsync(id, DirectivePlan());
        var first = await SeedTurnAsync(id, 1, "First question?", "a", answer: "The first answer.");
        await SeedEvaluationAsync(
            id, first, new EvaluationDirectiveModel(EvaluationDirectiveTypes.Difficulty, null, null));
        await SeedTurnAsync(id, 2, "Second question?", "b");

        await AnswerAsync(client, token, id, Guid.NewGuid(), "The second answer.");

        Assert.Contains("Difficulty: mid to architect.", TurnPrompt(ai, 3));
    }

    [Fact]
    public async Task The_wrap_up_prompt_is_used_with_three_minutes_or_less()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Closing question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id, activeSeconds: 1680);
        await SeedTurnAsync(id, 1, "First question?", await HighestWeightCompetencyAsync(id));

        await AnswerAsync(client, token, id, Guid.NewGuid(), "An answer.");

        Assert.Contains("closing question", TurnPrompt(ai, 2));
    }

    [Fact]
    public async Task A_follow_up_keeps_the_answered_competency()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Follow-up question?", isFollowUp: true) };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);
        var competency = await HighestWeightCompetencyAsync(id);
        await SeedTurnAsync(id, 1, "First question?", competency);

        var response = await AnswerAsync(client, token, id, Guid.NewGuid(), "An answer.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var turn = (await ApiClient.ReadJson(response)).GetProperty("latestTurn");
        Assert.Equal(competency, turn.GetProperty("competencyKey").GetString());
        Assert.True(turn.GetProperty("isFollowUp").GetBoolean());
    }

    [Fact]
    public async Task Scheduled_coverage_follows_the_planner()
    {
        var plan = new InterviewPlan(
            "dotnet-backend-engineer",
            1,
            "r1",
            "mid",
            "mid",
            27,
            3,
            2,
            InterviewPlanner.PromptVersion,
            "test-reasoning",
            new Dictionary<string, decimal>(StringComparer.Ordinal) { ["concept"] = 1m },
            new PlanDifficulty("junior", "senior"),
            new AdaptationRules(3, 2),
            [
                new PlanCompetency("a", "A", 0.6m, 10, 1, "mid", "objective", []),
                new PlanCompetency("b", "B", 0.4m, 17, 3, "mid", "objective", []),
            ]);
        var expected = Planner.NextCompetency(plan, [new PlanTurnEvidence("a", false)]);
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);
        await SetPlanAsync(id, plan);
        await SeedTurnAsync(id, 1, "First question?", "a");

        var response = await AnswerAsync(client, token, id, Guid.NewGuid(), "An answer.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            expected,
            (await ApiClient.ReadJson(response)).GetProperty("latestTurn").GetProperty("competencyKey").GetString());
    }

    [Fact]
    public async Task An_empty_or_oversized_generated_question_persists_no_turn()
    {
        var ai = new FakeAiProvider { Respond = _ => Question(new string('q', 2001)) };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);
        var turnId = await SeedTurnAsync(id, 1, "First question?", await HighestWeightCompetencyAsync(id));

        var response = await AnswerAsync(client, token, id, Guid.NewGuid(), "An answer.");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("AI_OUTPUT_INVALID", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        Assert.Equal(1, await CountTurnsAsync(id));
        Assert.Equal("An answer.", (await ReadTurnAsync(turnId)).Answer);
    }

    [Fact]
    public async Task Over_reservation_pauses_with_the_budget_reason()
    {
        var id = await CreateAsyncWithoutAiAsync();
        await SetActiveAsync(id);
        await SeedTurnAsync(id, 1, "First question?", await HighestWeightCompetencyAsync(id));
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage(), recordLedger: true);
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await AnswerAsync(client, token, id, Guid.NewGuid(), "An answer.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var interview = (await ApiClient.ReadJson(response)).GetProperty("interview");
        Assert.Equal(InterviewStatuses.Paused, interview.GetProperty("status").GetString());
        Assert.Equal("budget", interview.GetProperty("pausedReason").GetString());
        Assert.Equal(0m, interview.GetProperty("reservationPhp").GetDecimal());
        Assert.Equal("released", await ReservationStatusAsync(id));
        Assert.Equal(2, await CountTurnsAsync(id));
    }

    [Fact]
    public async Task Generation_and_correction_rows_are_unique_in_the_ledger()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Opening question?", type: "not-a-type") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage(), recordLedger: true);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsyncWithoutAiAsync();

        await PostAsync(client, token, id, "start");

        await using var db = Factory.CreateDbContext();
        var rows = await db.AiUsageLedger.AsNoTracking()
            .Where(entry => entry.OperationId.StartsWith($"interview:{id}:turn:1"))
            .Select(entry => entry.OperationId)
            .ToListAsync(Ct);
        Assert.Contains(rows, operationId => operationId.Contains(":gen:", StringComparison.Ordinal));
        Assert.Contains(rows, operationId => operationId.Contains(":fix:", StringComparison.Ordinal));
        Assert.Equal(rows.Count, rows.Distinct().Count());
    }

    [Fact]
    public async Task A_retry_gets_a_fresh_ledger_operation_id()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage(), recordLedger: true);
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsyncWithoutAiAsync();
        await SetActiveAsync(id);
        await SeedTurnAsync(id, 1, "First question?", await HighestWeightCompetencyAsync(id));
        var answerId = Guid.NewGuid();
        ai.Fail = new InterviewCoach.Application.Ai.AiProviderException();
        await AnswerAsync(client, token, id, answerId, "An answer.");
        ai.Fail = null;

        await AnswerAsync(client, token, id, answerId, text: null);

        await using var db = Factory.CreateDbContext();
        var rows = await db.AiUsageLedger.AsNoTracking()
            .Where(entry => entry.OperationId.StartsWith($"interview:{id}:turn:2:gen:"))
            .Select(entry => entry.OperationId)
            .ToListAsync(Ct);
        Assert.Equal(2, rows.Distinct().Count());
    }

    [Fact]
    public async Task Concurrent_replays_persist_one_turn()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);
        await SeedTurnAsync(id, 1, "First question?", await HighestWeightCompetencyAsync(id));
        var answerId = Guid.NewGuid();
        ai.Fail = new InterviewCoach.Application.Ai.AiProviderException();
        await AnswerAsync(client, token, id, answerId, "An answer.");
        ai.Fail = null;

        var responses = await Task.WhenAll(
            AnswerAsync(client, token, id, answerId, text: null),
            AnswerAsync(client, token, id, answerId, text: null));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Equal(2, await CountTurnsAsync(id));
    }

    [Fact]
    public async Task Concurrent_answers_with_different_ids_do_not_overwrite_a_turn()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);
        await SeedTurnAsync(id, 1, "First question?", await HighestWeightCompetencyAsync(id));

        var responses = await Task.WhenAll(
            AnswerAsync(client, token, id, Guid.NewGuid(), "First answer."),
            AnswerAsync(client, token, id, Guid.NewGuid(), "Second answer."));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(2, await CountTurnsAsync(id));
    }

    [Fact]
    public async Task Unknown_interview_is_404_on_start_answers_and_transcript()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = Guid.NewGuid();

        foreach (var response in new[]
        {
            await PostAsync(client, token, id, "start"),
            await AnswerAsync(client, token, id, Guid.NewGuid(), "An answer."),
            await client.GetAsync($"/api/v1/interviews/{id}/transcript", Ct),
        })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("INTERVIEW_NOT_FOUND", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task Transcript_sweeps_a_stale_interview()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id, lastSeenSecondsAgo: 300);

        var transcript = await GetTranscriptAsync(client, id);

        Assert.Equal(InterviewStatuses.Interrupted, transcript.GetProperty("interview").GetProperty("status").GetString());
        Assert.Equal("released", await ReservationStatusAsync(id));
    }

    [Fact]
    public async Task Transcript_returns_turns_in_sequence_order()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        var competency = await HighestWeightCompetencyAsync(id);
        var answerId = Guid.NewGuid();
        await SeedTurnAsync(id, 2, "Second question?", competency, answer: "Second answer.", answerId: null);
        await SeedTurnAsync(id, 1, "First question?", competency, answer: "First answer.", answerId: answerId);

        var transcript = await GetTranscriptAsync(client, id);
        var turns = transcript.GetProperty("turns").EnumerateArray().ToList();

        Assert.Equal(new[] { 1, 2 }, turns.Select(turn => turn.GetProperty("sequence").GetInt32()));
        Assert.Equal(answerId, turns[0].GetProperty("answerId").GetGuid());
        Assert.Equal(JsonValueKind.Null, turns[1].GetProperty("answerId").ValueKind);
        Assert.All(turns, turn =>
        {
            Assert.Empty(turn.GetProperty("hints").EnumerateArray());
            Assert.False(turn.GetProperty("isHinted").GetBoolean());
        });
    }

    [Fact]
    public async Task Consent_failure_is_403_and_keeps_the_answer()
    {
        var ai = new FakeAiProvider { Fail = new InterviewCoach.Application.Ai.AiConsentRequiredException() };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await SetActiveAsync(id);
        var turnId = await SeedTurnAsync(id, 1, "First question?", await HighestWeightCompetencyAsync(id));

        var response = await AnswerAsync(client, token, id, Guid.NewGuid(), "An answer.");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("CONSENT_REQUIRED", (await ApiClient.ReadJson(response)).GetProperty("code").GetString());
        Assert.Equal("An answer.", (await ReadTurnAsync(turnId)).Answer);
    }

    [Fact]
    public async Task Text_dotnet_prompt_includes_code_writing_guidance_and_no_python_guidance()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Opening question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);

        await PostAsync(client, token, id, "start");

        var prompt = TurnPrompt(ai, 1);
        Assert.Contains(CodingExerciseTemplates.CodeWritingGuidance, prompt);
        Assert.DoesNotContain("Python", prompt);
        Assert.DoesNotContain(CodingExerciseTemplates.PythonSnippetGuidance, prompt);
        Assert.DoesNotContain("Question type behavioral", prompt);
    }

    [Fact]
    public async Task Engineering_manager_prompt_includes_behavioral_question_guidance()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Opening question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/interviews",
            token,
            new
            {
                careerProfileKey = "engineering-manager",
                targetLevel = "senior",
                mode = "interview",
                channel = "text",
            });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = IdOf(await ApiClient.ReadJson(created));

        await PostAsync(client, token, id, "start");

        var prompt = TurnPrompt(ai, 1);
        Assert.Contains("Question type behavioral", prompt);
        Assert.Contains("specific, believable past example", prompt);
        Assert.DoesNotContain(CodingExerciseTemplates.CodeWritingGuidance, prompt);
    }

    [Fact]
    public async Task Historical_dotnet_v1_prompt_has_no_python_guidance()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Opening question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAsync(client, token);
        await using (var db = Factory.CreateDbContext())
        {
            var version = await db.CareerProfileVersions
                .Include(row => row.CareerProfile)
                .SingleAsync(
                    row => row.CareerProfile.ProfileKey == "dotnet-backend-engineer" && row.VersionNumber == 1,
                    Ct);
            var interview = await db.Interviews.SingleAsync(row => row.Id == id, Ct);
            var plan = JsonNode.Parse(interview.Plan)!.AsObject();
            plan["questionTypeMix"]!.AsObject().Remove("codeWriting");

            await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE interviews
                SET career_profile_version_id = {version.Id}, profile_version_number = 1,
                    rubric_version = {version.RubricVersion}, plan = {plan.ToJsonString()}::jsonb
                WHERE id = {id}
                """,
                Ct);
        }

        await PostAsync(client, token, id, "start");

        var prompt = TurnPrompt(ai, 1);
        Assert.DoesNotContain("Python", prompt);
        Assert.DoesNotContain(CodingExerciseTemplates.PythonSnippetGuidance, prompt);
        Assert.DoesNotContain(CodingExerciseTemplates.CodeWritingGuidance, prompt);
    }

    [Fact]
    public async Task Historical_ai_v1_prompt_includes_python_snippet_guidance()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Opening question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAiInterviewAsync(client, token);
        await using (var db = Factory.CreateDbContext())
        {
            var version = await db.CareerProfileVersions
                .Include(row => row.CareerProfile)
                .SingleAsync(
                    row => row.CareerProfile.ProfileKey == "ai-engineer" && row.VersionNumber == 1,
                    Ct);
            var interview = await db.Interviews.SingleAsync(row => row.Id == id, Ct);
            var plan = JsonNode.Parse(interview.Plan)!.AsObject();
            plan["questionTypeMix"]!.AsObject().Remove("codeWriting");

            await db.Database.ExecuteSqlAsync(
                $"""
                UPDATE interviews
                SET career_profile_version_id = {version.Id}, profile_version_number = 1,
                    rubric_version = {version.RubricVersion}, plan = {plan.ToJsonString()}::jsonb
                WHERE id = {id}
                """,
                Ct);
        }

        await PostAsync(client, token, id, "start");

        var prompt = TurnPrompt(ai, 1);
        Assert.Contains(CodingExerciseTemplates.PythonSnippetGuidance, prompt);
        Assert.Contains("Python", prompt);
        Assert.DoesNotContain(CodingExerciseTemplates.CodeWritingGuidance, prompt);
        Assert.DoesNotContain(CodingExerciseTemplates.PythonCodeWritingGuidance, prompt);
    }

    [Fact]
    public async Task Ai_v2_prompt_includes_python_code_writing_guidance()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Opening question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAiInterviewAsync(client, token);

        await PostAsync(client, token, id, "start");

        var prompt = TurnPrompt(ai, 1);
        Assert.Contains(CodingExerciseTemplates.PythonCodeWritingGuidance, prompt);
        Assert.DoesNotContain(CodingExerciseTemplates.PythonSnippetGuidance, prompt);
        Assert.DoesNotContain(CodingExerciseTemplates.CodeWritingGuidance, prompt);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("\"\"")]
    [InlineData("[]")]
    [InlineData("[{\"language\":\"ruby\",\"editorMode\":\"static-review\",\"staticReview\":true,\"execution\":false}]")]
    [InlineData("[{\"language\":\"python\",\"editorMode\":\"static-review\",\"staticReview\":false,\"execution\":false}]")]
    [InlineData("[{\"language\":\"python\",\"editorMode\":\"static-review\",\"staticReview\":true,\"execution\":true}]")]
    [InlineData("[{\"language\":\"python\",\"editorMode\":\"full-editor\",\"staticReview\":true,\"execution\":false}]")]
    public async Task Invalid_or_disabled_capabilities_fall_back_to_csharp_and_snippet_guidance(string capabilities)
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Opening question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAiInterviewAsync(client, token);
        var original = await ReadCurrentCapabilitiesAsync("ai-engineer");

        try
        {
            await SetCurrentCapabilitiesAsync("ai-engineer", capabilities);
            await PostAsync(client, token, id, "start");

            var prompt = TurnPrompt(ai, 1);
            Assert.Contains(CodingExerciseTemplates.CodeWritingGuidance, prompt);
            Assert.Contains(CodingExerciseTemplates.PythonSnippetGuidance, prompt);
            Assert.DoesNotContain(CodingExerciseTemplates.PythonCodeWritingGuidance, prompt);
        }
        finally
        {
            await SetCurrentCapabilitiesAsync("ai-engineer", original);
        }
    }

    [Fact]
    public async Task Snippet_only_plan_without_capability_has_no_code_writing_guidance()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Opening question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateAiInterviewAsync(client, token);
        var original = await ReadCurrentCapabilitiesAsync("ai-engineer");

        try
        {
            await SetCurrentCapabilitiesAsync("ai-engineer", "[]");
            await using (var db = Factory.CreateDbContext())
            {
                var interview = await db.Interviews.SingleAsync(row => row.Id == id, Ct);
                var plan = JsonNode.Parse(interview.Plan)!.AsObject();
                plan["questionTypeMix"]!.AsObject().Remove("codeWriting");
                await db.Database.ExecuteSqlAsync(
                    $"UPDATE interviews SET plan = {plan.ToJsonString()}::jsonb WHERE id = {id}",
                    Ct);
            }

            await PostAsync(client, token, id, "start");

            var prompt = TurnPrompt(ai, 1);
            Assert.Contains(CodingExerciseTemplates.PythonSnippetGuidance, prompt);
            Assert.DoesNotContain(CodingExerciseTemplates.CodeWritingGuidance, prompt);
            Assert.DoesNotContain(CodingExerciseTemplates.PythonCodeWritingGuidance, prompt);
        }
        finally
        {
            await SetCurrentCapabilitiesAsync("ai-engineer", original);
        }
    }

    [Fact]
    public async Task A_themed_interview_starts_with_the_fixed_opening_without_an_ai_call()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Never used?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateThemedAsync(client, token);

        var response = await PostAsync(client, token, id, "start");

        var turn = (await ApiClient.ReadJson(response)).GetProperty("latestTurn");
        Assert.Equal(BehavioralThemes.OpeningQuestion, turn.GetProperty("question").GetString());
        Assert.Equal(BehavioralThemes.IntroductionKey, turn.GetProperty("competencyKey").GetString());
        Assert.Equal("behavioral", turn.GetProperty("questionType").GetString());
        Assert.Equal(0, ai.CallCount);
    }

    [Fact]
    public async Task The_theme_is_asked_in_the_last_six_minutes()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Conflict question?", type: "behavioral") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateThemedAsync(client, token);
        await SetActiveAsync(id, activeSeconds: 1440);
        await SeedTurnAsync(id, 1, BehavioralThemes.OpeningQuestion, BehavioralThemes.IntroductionKey);

        var response = await AnswerAsync(client, token, id, Guid.NewGuid(), "About me.");

        var turn = (await ApiClient.ReadJson(response)).GetProperty("latestTurn");
        Assert.Equal("behavioral.conflict", turn.GetProperty("competencyKey").GetString());
        Assert.Equal("behavioral", turn.GetProperty("questionType").GetString());
        Assert.False(turn.GetProperty("isFollowUp").GetBoolean());
        var prompt = TurnPrompt(ai, 2);
        Assert.Contains("A disagreement with a colleague or a manager", prompt);
        Assert.DoesNotContain("If a follow-up is useful", prompt);
    }

    [Fact]
    public async Task The_closing_question_follows_the_theme_without_an_ai_call()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Never used?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateThemedAsync(client, token);
        await SetActiveAsync(id, activeSeconds: 1620);
        await SeedTurnAsync(id, 1, "Conflict question?", "behavioral.conflict");

        var response = await AnswerAsync(client, token, id, Guid.NewGuid(), "A conflict.");

        var turn = (await ApiClient.ReadJson(response)).GetProperty("latestTurn");
        Assert.Equal(BehavioralThemes.ClosingQuestion, turn.GetProperty("question").GetString());
        Assert.Equal(BehavioralThemes.ClosingKey, turn.GetProperty("competencyKey").GetString());
        Assert.Equal("behavioral", turn.GetProperty("questionType").GetString());
        Assert.DoesNotContain(ai.Calls, call => call.OperationId.Contains(":turn:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task With_no_theme_yet_the_theme_comes_before_the_closing_question()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Conflict question?", type: "behavioral") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateThemedAsync(client, token);
        await SetActiveAsync(id, activeSeconds: 1620);
        await SeedTurnAsync(id, 1, "First question?", await HighestWeightCompetencyAsync(id));

        var theme = await ApiClient.ReadJson(await AnswerAsync(client, token, id, Guid.NewGuid(), "An answer."));
        var closing = await ApiClient.ReadJson(await AnswerAsync(client, token, id, Guid.NewGuid(), "A conflict."));

        Assert.Equal("behavioral.conflict", theme.GetProperty("latestTurn").GetProperty("competencyKey").GetString());
        Assert.Equal(
            BehavioralThemes.ClosingQuestion,
            closing.GetProperty("latestTurn").GetProperty("question").GetString());
    }

    [Fact]
    public async Task The_closing_answer_ends_the_interview_and_so_does_its_replay()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Never used?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateThemedAsync(client, token);
        await SetActiveAsync(id);
        await SeedTurnAsync(id, 1, BehavioralThemes.ClosingQuestion, BehavioralThemes.ClosingKey);
        var answerId = Guid.NewGuid();

        var ended = await ApiClient.ReadJson(await AnswerAsync(client, token, id, answerId, "My questions."));

        Assert.True(ended.GetProperty("ended").GetBoolean());
        Assert.Equal(1, await CountTurnsAsync(id));
        await using (var db = Factory.CreateDbContext())
        {
            Assert.True(await db.InterviewReports.AnyAsync(row => row.InterviewId == id, Ct));
        }

        await SetActiveAsync(id);
        var replay = await ApiClient.ReadJson(await AnswerAsync(client, token, id, answerId, text: null));

        Assert.True(replay.GetProperty("ended").GetBoolean());
        Assert.Equal(1, await CountTurnsAsync(id));
        Assert.DoesNotContain(ai.Calls, call => call.OperationId.Contains(":turn:", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_voice_turn_after_the_closing_answer_still_ends_the_interview(bool replay)
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Never used?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateThemedAsync(client, token);
        await SetActiveAsync(id);
        var answerId = Guid.NewGuid();
        await SeedTurnAsync(
            id, 1, BehavioralThemes.ClosingQuestion, BehavioralThemes.ClosingKey,
            answer: "My questions.", answerId: answerId);
        await SeedTurnAsync(id, 2, "A voice reply.", await HighestWeightCompetencyAsync(id));

        var response = await AnswerAsync(client, token, id, replay ? answerId : Guid.NewGuid(), "Goodbye.");

        Assert.True((await ApiClient.ReadJson(response)).GetProperty("ended").GetBoolean());
        Assert.Equal(2, await CountTurnsAsync(id));
        Assert.DoesNotContain(ai.Calls, call => call.OperationId.Contains(":turn:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_theme_that_used_its_follow_up_gets_no_second_one()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Next question?") };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateThemedAsync(client, token);
        await SetActiveAsync(id);
        await SeedTurnAsync(id, 1, "Conflict question?", "behavioral.conflict", answer: "A conflict.");
        await SeedTurnAsync(id, 2, "And then?", "behavioral.conflict", isFollowUp: true);

        await AnswerAsync(client, token, id, Guid.NewGuid(), "Then we agreed.");

        var prompt = TurnPrompt(ai, 3);
        Assert.Contains("Do not ask a follow-up", prompt);
        Assert.DoesNotContain("If a follow-up is useful", prompt);
    }

    [Fact]
    public async Task Behavioral_follow_ups_do_not_count_against_a_competency()
    {
        var ai = new FakeAiProvider { Respond = _ => Question("Follow-up question?", isFollowUp: true) };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var id = await CreateThemedAsync(client, token);
        await SetActiveAsync(id);
        var competency = await HighestWeightCompetencyAsync(id);
        await SeedTurnAsync(id, 1, "And then?", "behavioral.conflict", isFollowUp: true, answer: "One.");
        await SeedTurnAsync(id, 2, "And then?", "behavioral.conflict", isFollowUp: true, answer: "Two.");
        await SeedTurnAsync(id, 3, "Technical question?", competency);

        var response = await AnswerAsync(client, token, id, Guid.NewGuid(), "An answer.");

        var turn = (await ApiClient.ReadJson(response)).GetProperty("latestTurn");
        Assert.Equal(competency, turn.GetProperty("competencyKey").GetString());
        Assert.True(turn.GetProperty("isFollowUp").GetBoolean());
    }

    private async Task<Guid> CreateThemedAsync(HttpClient client, string token) =>
        IdOf(await ApiClient.ReadJson(await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/interviews",
            token,
            new
            {
                careerProfileKey = "dotnet-backend-engineer",
                targetLevel = "senior",
                mode = "interview",
                channel = "text",
                durationLimitMinutes = 30,
            })));

    private async Task<Guid> CreateAiInterviewAsync(HttpClient client, string token)
    {
        var created = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/interviews",
            token,
            new
            {
                careerProfileKey = "ai-engineer",
                targetLevel = "junior",
                mode = "interview",
                channel = "text",
            });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return IdOf(await ApiClient.ReadJson(created));
    }

    private async Task<string> ReadCurrentCapabilitiesAsync(string profileKey)
    {
        await using var db = Factory.CreateDbContext();
        return await db.CareerProfileVersions
            .AsNoTracking()
            .Where(version => version.CareerProfile.ProfileKey == profileKey
                && version.VersionNumber == version.CareerProfile.CurrentVersionNumber)
            .Select(version => version.CodingCapabilities)
            .SingleAsync(Ct);
    }

    private async Task SetCurrentCapabilitiesAsync(string profileKey, string capabilities)
    {
        await using var db = Factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE career_profile_versions
            SET coding_capabilities = {capabilities}::jsonb
            WHERE career_profile_id = (SELECT id FROM career_profiles WHERE profile_key = {profileKey})
              AND version_number = (SELECT current_version_number FROM career_profiles WHERE profile_key = {profileKey})
            """,
            Ct);
    }

    [Fact]
    public async Task Signed_out_requests_are_401_and_turn_mutations_need_the_csrf_token()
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
                (await anonymous.GetAsync($"/api/v1/interviews/{id}/transcript", Ct)).StatusCode);
        }

        var (client, _) = await ApiClient.SignedInAsync(host);
        var start = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/interviews/{id}/start", null, null);
        var answer = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/interviews/{id}/answers",
            null,
            new { answerId = Guid.NewGuid(), text = "An answer." });

        Assert.Equal(HttpStatusCode.BadRequest, start.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
    }

    private async Task<Guid> CreateAsync(HttpClient client, string token) =>
        IdOf(await ApiClient.ReadJson(
            await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/interviews", token, Body())));

    private async Task<Guid> CreateAsyncWithoutAiAsync()
    {
        using var host = Factory.WithConfig();
        var (client, token) = await ApiClient.SignedInAsync(host);
        return await CreateAsync(client, token);
    }

    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string token,
        Guid id,
        string action) =>
        await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/{action}", token, null);

    private static Task<HttpResponseMessage> AnswerAsync(
        HttpClient client,
        string token,
        Guid id,
        Guid answerId,
        string? text) =>
        ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/interviews/{id}/answers",
            token,
            new { answerId, text });

    private static async Task<JsonElement> GetTranscriptAsync(HttpClient client, Guid id) =>
        await ApiClient.ReadJson(await client.GetAsync($"/api/v1/interviews/{id}/transcript", Ct));

    private async Task<string> HighestWeightCompetencyAsync(Guid id)
    {
        var row = await ReadInterviewAsync(id);
        return Planner.Parse(row.Plan).Competencies
            .OrderByDescending(competency => competency.Weight)
            .First()
            .Key;
    }

    private async Task<string> FirstQuestionTypeAsync(Guid id)
    {
        var row = await ReadInterviewAsync(id);
        return Planner.Parse(row.Plan).QuestionTypeMix.Keys.OrderBy(key => key, StringComparer.Ordinal).First();
    }

    private async Task<Interview> ReadInterviewAsync(Guid id)
    {
        await using var db = Factory.CreateDbContext();
        return await db.Interviews.AsNoTracking().SingleAsync(interview => interview.Id == id, Ct);
    }

    private async Task<InterviewTurn> ReadTurnAsync(Guid id)
    {
        await using var db = Factory.CreateDbContext();
        return await db.InterviewTurns.AsNoTracking().SingleAsync(turn => turn.Id == id, Ct);
    }

    private async Task<int> CountTurnsAsync(Guid id)
    {
        await using var db = Factory.CreateDbContext();
        return await db.InterviewTurns.CountAsync(turn => turn.InterviewId == id, Ct);
    }

    private async Task<Guid> SeedTurnAsync(
        Guid interviewId,
        int sequence,
        string question,
        string competencyKey,
        bool isFollowUp = false,
        string? answer = null,
        Guid? answerId = null)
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
            IsFollowUp = isFollowUp,
            QuestionType = "concept",
            AnswerId = answerId,
            CreatedAt = now,
            AnsweredAt = answer is null ? null : now,
        };
        db.InterviewTurns.Add(turn);
        await db.SaveChangesAsync(Ct);
        return turn.Id;
    }

    private async Task SetActiveAsync(
        Guid id,
        int activeSeconds = 0,
        int lastSeenSecondsAgo = 0)
    {
        var now = DateTimeOffset.UtcNow;
        var lastSeen = now.AddSeconds(-lastSeenSecondsAgo);
        await ExecuteAsync(
            $"UPDATE interviews SET status = {InterviewStatuses.Active}, active_seconds = {activeSeconds}, last_seen_at = {lastSeen}, last_checkpoint_at = {now}, started_at = {now} WHERE id = {id}");
    }

    private async Task SetLastSeenAsync(Guid id, int secondsAgo)
    {
        var lastSeen = DateTimeOffset.UtcNow.AddSeconds(-secondsAgo);
        await ExecuteAsync($"UPDATE interviews SET last_seen_at = {lastSeen} WHERE id = {id}");
    }

    private async Task SetPlanAsync(Guid id, InterviewPlan plan) =>
        await ExecuteAsync($"UPDATE interviews SET plan = {Planner.Serialize(plan)}::jsonb WHERE id = {id}");

    private async Task SeedEvaluationAsync(Guid interviewId, Guid turnId, EvaluationDirectiveModel? directive)
    {
        await using var db = Factory.CreateDbContext();
        var interview = await db.Interviews.AsNoTracking().SingleAsync(row => row.Id == interviewId, Ct);
        var now = DateTimeOffset.UtcNow;
        var existing = await db.AnswerEvaluations.SingleOrDefaultAsync(row => row.TurnId == turnId, Ct);
        if (existing is not null)
        {
            // The answer path already evaluated this Turn; this test replaces that row's directive.
            db.AnswerEvaluations.Remove(existing);
            await db.SaveChangesAsync(Ct);
        }

        db.AnswerEvaluations.Add(new AnswerEvaluation
        {
            Id = Guid.NewGuid(),
            InterviewId = interviewId,
            TurnId = turnId,
            JudgedLevel = "mid",
            RubricVersion = interview.RubricVersion,
            Scores = """{"dimensions":[],"strengths":[],"weaknesses":[],"improvedAnswer":""}""",
            Directive = JsonSerializer.Serialize(directive, JsonOptions),
            ModelId = "test-reasoning",
            PromptVersion = "answer-eval-1",
            CreatedAt = now,
            UpdatedAt = now,
        });
        await db.SaveChangesAsync(Ct);
    }

    private static string TurnPrompt(FakeAiProvider ai, int sequence) =>
        ai.Calls.Single(call => call.OperationId.Contains($":turn:{sequence}:gen:", StringComparison.Ordinal))
            .UserContent;

    private static int EvalCallCount(FakeAiProvider ai) =>
        ai.Calls.Count(call => call.OperationId.Contains(":eval:", StringComparison.Ordinal));

    private static InterviewPlan DirectivePlan() => new(
        "dotnet-backend-engineer",
        1,
        "r1",
        "mid",
        "mid",
        27,
        3,
        2,
        InterviewPlanner.PromptVersion,
        "test-reasoning",
        new Dictionary<string, decimal>(StringComparer.Ordinal) { ["concept"] = 1m },
        new PlanDifficulty("junior", "senior"),
        new AdaptationRules(3, 2),
        [
            new PlanCompetency("a", "A", 0.9m, 10, 4, "mid", "objective", []),
            new PlanCompetency("b", "B", 0.5m, 10, 3, "mid", "objective", []),
            new PlanCompetency("c", "C", 0.1m, 7, 1, "mid", "objective", []),
        ]);

    private async Task ReleaseReservationAsync(Guid id) =>
        await ExecuteAsync(
            $"UPDATE ai_usage_ledger SET reservation_status = 'released', actual_cost_php = 0, reconciled_at = now() WHERE id = (SELECT reservation_ledger_entry_id FROM interviews WHERE id = {id})");

    private async Task<string> ReservationStatusAsync(Guid id)
    {
        await using var db = Factory.CreateDbContext();
        return await db.AiUsageLedger.AsNoTracking()
            .Where(entry => entry.OperationId == $"interview:{id}:reservation")
            .Select(entry => entry.ReservationStatus)
            .SingleAsync(Ct);
    }

    private async Task ExecuteAsync(FormattableString sql)
    {
        await using var db = Factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(sql, Ct);
    }

    private static Guid IdOf(JsonElement created) =>
        created.GetProperty("interview").GetProperty("id").GetGuid();

    private static TurnModel Question(string question, bool isFollowUp = false, string type = "concept") =>
        new(question, isFollowUp, type);

    private static object Body() => new
    {
        careerProfileKey = "dotnet-backend-engineer",
        // Junior plans have no behavioral round, so the provider writes the opening question.
        targetLevel = "junior",
        mode = "interview",
        channel = "text",
    };
}
