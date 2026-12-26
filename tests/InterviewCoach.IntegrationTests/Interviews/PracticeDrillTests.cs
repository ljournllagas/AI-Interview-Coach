using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Deletion;
using InterviewCoach.Infrastructure.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.Interviews;

[Collection("api-interviews")]
public sealed class PracticeDrillTests(ApiFactory factory) : InterviewTestBase(factory)
{
    [Fact]
    public async Task Create_returns_201_location_and_ready_view_snapshot()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        Guid interviewId;
        Guid turnId;
        string profileKey;
        string profileDisplayName;
        int profileVersionNumber;
        string competencyKey;
        string competencyDisplayName;
        await using (var db = Factory.CreateDbContext())
        {
            var seeded = await SeedGradedTurnAsync(db);
            interviewId = seeded.InterviewId;
            turnId = seeded.TurnId;
            profileKey = seeded.ProfileKey;
            profileDisplayName = seeded.ProfileDisplayName;
            profileVersionNumber = seeded.ProfileVersionNumber;
            competencyKey = seeded.CompetencyKey;
            competencyDisplayName = seeded.CompetencyDisplayName;
        }

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/interviews/{interviewId}/turns/{turnId}/practice-drills",
            token,
            null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        var id = body.GetProperty("id").GetGuid();
        Assert.Equal($"/api/v1/practice-drills/{id}", response.Headers.Location?.OriginalString);
        Assert.Equal("ready", body.GetProperty("status").GetString());
        Assert.Equal(interviewId, body.GetProperty("sourceInterviewId").GetGuid());
        Assert.Equal(turnId, body.GetProperty("sourceTurnId").GetGuid());
        Assert.Equal("Engineer", body.GetProperty("sourceInterviewTitle").GetString());
        Assert.Equal(profileKey, body.GetProperty("careerProfileKey").GetString());
        Assert.Equal(profileDisplayName, body.GetProperty("careerProfileDisplayName").GetString());
        Assert.Equal(profileVersionNumber, body.GetProperty("profileVersionNumber").GetInt32());
        Assert.Equal(competencyKey, body.GetProperty("competencyKey").GetString());
        Assert.Equal(competencyDisplayName, body.GetProperty("competencyDisplayName").GetString());
        Assert.Equal("How do you prevent deadlocks?", body.GetProperty("question").GetString());
        Assert.Equal("concept", body.GetProperty("questionType").GetString());
        Assert.Equal("mid", body.GetProperty("targetLevel").GetString());
        Assert.Equal("mid", body.GetProperty("judgedLevel").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, body.GetProperty("answer").ValueKind);
        Assert.Equal(System.Text.Json.JsonValueKind.Null, body.GetProperty("answerId").ValueKind);
        Assert.Equal(System.Text.Json.JsonValueKind.Null, body.GetProperty("evaluation").ValueKind);
        AssertReadyOriginal(body);
        Assert.Equal(0, ai.CallCount);

        var read = await client.GetAsync($"/api/v1/practice-drills/{id}", Ct);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        var readBody = await ApiClient.ReadJson(read);
        Assert.Equal(id, readBody.GetProperty("id").GetGuid());
        Assert.Equal("ready", readBody.GetProperty("status").GetString());
        Assert.Equal(interviewId, readBody.GetProperty("sourceInterviewId").GetGuid());
        Assert.Equal(turnId, readBody.GetProperty("sourceTurnId").GetGuid());
        Assert.Equal("Engineer", readBody.GetProperty("sourceInterviewTitle").GetString());
        Assert.Equal(profileKey, readBody.GetProperty("careerProfileKey").GetString());
        Assert.Equal(profileDisplayName, readBody.GetProperty("careerProfileDisplayName").GetString());
        Assert.Equal(profileVersionNumber, readBody.GetProperty("profileVersionNumber").GetInt32());
        Assert.Equal(competencyKey, readBody.GetProperty("competencyKey").GetString());
        Assert.Equal(competencyDisplayName, readBody.GetProperty("competencyDisplayName").GetString());
        Assert.Equal("How do you prevent deadlocks?", readBody.GetProperty("question").GetString());
        Assert.Equal("concept", readBody.GetProperty("questionType").GetString());
        Assert.Equal("mid", readBody.GetProperty("targetLevel").GetString());
        Assert.Equal("mid", readBody.GetProperty("judgedLevel").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, readBody.GetProperty("answer").ValueKind);
        Assert.Equal(System.Text.Json.JsonValueKind.Null, readBody.GetProperty("answerId").ValueKind);
        Assert.Equal(System.Text.Json.JsonValueKind.Null, readBody.GetProperty("answeredAt").ValueKind);
        Assert.Equal(System.Text.Json.JsonValueKind.Null, readBody.GetProperty("evaluatedAt").ValueKind);
        Assert.Equal(System.Text.Json.JsonValueKind.Null, readBody.GetProperty("evaluation").ValueKind);
        AssertReadyOriginal(readBody);
    }

    [Fact]
    public async Task Create_uses_fallbacks_for_blank_role_title_and_unmapped_competency()
    {
        using var host = Factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededTurn seeded;
        await using (var db = Factory.CreateDbContext())
        {
            seeded = await SeedGradedTurnAsync(
                db,
                targetRoleTitle: "  ",
                competencyKeyOverride: "unmapped.competency");
        }

        var response = await ApiClient.SendAsync(client, HttpMethod.Post, PathFor(seeded), token, null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("Interview", body.GetProperty("sourceInterviewTitle").GetString());
        Assert.Equal("unmapped.competency", body.GetProperty("competencyKey").GetString());
        Assert.Equal("unmapped.competency", body.GetProperty("competencyDisplayName").GetString());
    }

    [Fact]
    public async Task Create_allows_multiple_drills_for_the_same_turn()
    {
        using var host = Factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededTurn seeded;
        await using (var db = Factory.CreateDbContext())
        {
            seeded = await SeedGradedTurnAsync(db);
        }

        var first = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PathFor(seeded),
            token,
            null);
        var second = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PathFor(seeded),
            token,
            null);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var firstId = (await ApiClient.ReadJson(first)).GetProperty("id").GetGuid();
        var secondId = (await ApiClient.ReadJson(second)).GetProperty("id").GetGuid();
        Assert.NotEqual(firstId, secondId);
        await using var check = Factory.CreateDbContext();
        Assert.Equal(2, await check.PracticeDrills.CountAsync(Ct));
    }

    [Fact]
    public async Task Create_returns_fixed_errors_in_spec_order()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededTurn first;
        SeededTurn second;
        SeededTurn active;
        SeededTurn blank;
        SeededTurn noEvaluation;
        await using (var db = Factory.CreateDbContext())
        {
            first = await SeedGradedTurnAsync(db);
            second = await SeedGradedTurnAsync(db);
            active = await SeedGradedTurnAsync(db, InterviewStatuses.Active);
            blank = await SeedGradedTurnAsync(db, withAnswer: false);
            noEvaluation = await SeedGradedTurnAsync(db, withEvaluation: false);
        }

        var unknownInterview = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/interviews/{Guid.NewGuid()}/turns/{Guid.NewGuid()}/practice-drills",
            token,
            null);
        await AssertProblem(unknownInterview, HttpStatusCode.NotFound, "INTERVIEW_NOT_FOUND", "Interview not found.");

        var foreignTurn = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/interviews/{first.InterviewId}/turns/{second.TurnId}/practice-drills",
            token,
            null);
        await AssertProblem(foreignTurn, HttpStatusCode.NotFound, "TURN_NOT_FOUND", "Turn not found.");

        await using (var db = Factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync(
                $"UPDATE app_settings SET ai_consent_at = NULL, ai_consent_withdrawn_at = NULL",
                Ct);
        }
        var consent = await ApiClient.SendAsync(client, HttpMethod.Post, PathFor(first), token, null);
        await AssertProblem(consent, HttpStatusCode.Forbidden, "CONSENT_REQUIRED", "AI consent is required.");
        var unknownWhileRevoked = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/interviews/{Guid.NewGuid()}/turns/{Guid.NewGuid()}/practice-drills",
            token,
            null);
        await AssertProblem(unknownWhileRevoked, HttpStatusCode.NotFound, "INTERVIEW_NOT_FOUND", "Interview not found.");
        var activeWhileRevoked = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PathFor(active),
            token,
            null);
        await AssertProblem(activeWhileRevoked, HttpStatusCode.Forbidden, "CONSENT_REQUIRED", "AI consent is required.");
        await using (var db = Factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync(
                $"UPDATE app_settings SET ai_consent_at = now(), ai_consent_version = '2026-12-24-leaderboards', ai_consent_withdrawn_at = NULL",
                Ct);
        }

        var activeResponse = await ApiClient.SendAsync(client, HttpMethod.Post, PathFor(active), token, null);
        await AssertProblem(
            activeResponse,
            HttpStatusCode.Conflict,
            "PRACTICE_DRILL_SOURCE_NOT_ELIGIBLE",
            "Only a graded question from an ended interview can be practised.");
        var blankResponse = await ApiClient.SendAsync(client, HttpMethod.Post, PathFor(blank), token, null);
        await AssertProblem(
            blankResponse,
            HttpStatusCode.Conflict,
            "PRACTICE_DRILL_SOURCE_NOT_ELIGIBLE",
            "Only a graded question from an ended interview can be practised.");
        var noEvaluationResponse = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            PathFor(noEvaluation),
            token,
            null);
        await AssertProblem(
            noEvaluationResponse,
            HttpStatusCode.Conflict,
            "PRACTICE_DRILL_SOURCE_NOT_ELIGIBLE",
            "Only a graded question from an ended interview can be practised.");
        Assert.Equal(0, ai.CallCount);

        // Restore consent for any later cleanup assumptions.
        await using var restore = Factory.CreateDbContext();
        await restore.Database.ExecuteSqlAsync(
            $"UPDATE app_settings SET ai_consent_at = now(), ai_consent_version = '2026-12-24-leaderboards', ai_consent_withdrawn_at = NULL",
            Ct);
    }

    [Fact]
    public async Task Read_unknown_is_404_PRACTICE_DRILL_NOT_FOUND()
    {
        using var host = Factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage());
        var (client, _) = await ApiClient.SignedInAsync(host);

        var response = await client.GetAsync($"/api/v1/practice-drills/{Guid.NewGuid()}", Ct);

        await AssertProblem(response, HttpStatusCode.NotFound, "PRACTICE_DRILL_NOT_FOUND", "Practice drill not found.");
    }

    [Fact]
    public async Task Drills_require_authentication_and_antiforgery()
    {
        using var host = Factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage());
        SeededTurn seeded;
        await using (var db = Factory.CreateDbContext())
        {
            seeded = await SeedGradedTurnAsync(db);
        }

        using var anonymous = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/v1/practice-drills/{Guid.NewGuid()}", Ct)).StatusCode);
        var anonymousPost = await anonymous.PostAsync(PathFor(seeded), content: null, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousPost.StatusCode);

        var (client, token) = await ApiClient.SignedInAsync(host);
        var missingToken = await ApiClient.SendAsync(client, HttpMethod.Post, PathFor(seeded), null, null);
        Assert.Equal(HttpStatusCode.BadRequest, missingToken.StatusCode);
        var withToken = await ApiClient.SendAsync(client, HttpMethod.Post, PathFor(seeded), token, null);
        Assert.Equal(HttpStatusCode.Created, withToken.StatusCode);
        var drillId = (await ApiClient.ReadJson(withToken)).GetProperty("id").GetGuid();

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonymous.PostAsync($"/api/v1/practice-drills/{drillId}/evaluate", content: null, Ct)).StatusCode);
        using var anonymousAnswer = JsonContent.Create(new { answerId = Guid.NewGuid().ToString(), text = "Answer." });
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonymous.PostAsync($"/api/v1/practice-drills/{drillId}/answers", anonymousAnswer, Ct)).StatusCode);
        var missingAnswersToken = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/answers",
            null,
            new { answerId = Guid.NewGuid().ToString(), text = "Answer." });
        Assert.Equal(HttpStatusCode.BadRequest, missingAnswersToken.StatusCode);
        var missingEvaluateToken = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/evaluate",
            null,
            null);
        Assert.Equal(HttpStatusCode.BadRequest, missingEvaluateToken.StatusCode);
    }

    [Fact]
    public async Task Create_is_allowed_while_another_interview_is_open()
    {
        using var host = Factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededTurn ended;
        await using (var db = Factory.CreateDbContext())
        {
            ended = await SeedGradedTurnAsync(db);
            await SeedInterviewAsync(db, InterviewStatuses.Ready);
        }

        var response = await ApiClient.SendAsync(client, HttpMethod.Post, PathFor(ended), token, null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("ready", (await ApiClient.ReadJson(response)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Creation_does_not_create_an_interview_reservation_or_list_item()
    {
        using var host = Factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededTurn seeded;
        await using (var db = Factory.CreateDbContext())
        {
            seeded = await SeedGradedTurnAsync(db);
        }

        var response = await ApiClient.SendAsync(client, HttpMethod.Post, PathFor(seeded), token, null);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        await using var check = Factory.CreateDbContext();
        Assert.Equal(1, await check.Interviews.CountAsync(Ct));
        Assert.Equal(0, await check.AiUsageLedger.CountAsync(Ct));
        var listResponse = await client.GetAsync("/api/v1/interviews", Ct);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var list = await ApiClient.ReadJson(listResponse);
        Assert.Equal(1, list.GetArrayLength());
        Assert.Equal(seeded.InterviewId, list[0].GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Answers_persist_then_evaluate_and_show_stronger_original_answer_only_when_evaluated()
    {
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededTurn seeded;
        await using (var db = Factory.CreateDbContext())
        {
            seeded = await SeedGradedTurnAsync(db);
        }

        var drillId = await CreateDrillAsync(client, token, seeded);
        var before = await ReadDrillAsync(client, drillId);
        AssertReadyOriginal(before);
        Assert.Equal(JsonValueKind.Null, before.GetProperty("evaluation").ValueKind);
        var answerId = Guid.NewGuid();

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/answers",
            token,
            new { answerId = answerId.ToString(), text = "  New answer.  " });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("evaluated", body.GetProperty("status").GetString());
        Assert.Equal("New answer.", body.GetProperty("answer").GetString());
        Assert.Equal(answerId, body.GetProperty("answerId").GetGuid());
        Assert.Equal(JsonValueKind.String, body.GetProperty("answeredAt").ValueKind);
        Assert.Equal(JsonValueKind.String, body.GetProperty("evaluatedAt").ValueKind);
        var evaluation = body.GetProperty("evaluation");
        var dimension = evaluation.GetProperty("dimensions")[0];
        Assert.Equal("technical_accuracy", dimension.GetProperty("key").GetString());
        Assert.Equal("Technical Accuracy", dimension.GetProperty("displayName").GetString());
        Assert.Equal(8, dimension.GetProperty("score").GetInt32());
        Assert.True(dimension.GetProperty("assessed").GetBoolean());
        Assert.Equal("New evidence.", dimension.GetProperty("evidence").GetString());
        Assert.Equal("Clearer", evaluation.GetProperty("strengths")[0].GetString());
        Assert.Equal("Still vague", evaluation.GetProperty("weaknesses")[0].GetString());
        Assert.Equal("New improved answer.", evaluation.GetProperty("improvedAnswer").GetString());
        Assert.False(evaluation.TryGetProperty("directive", out _));
        var original = body.GetProperty("original");
        Assert.Equal("Old answer.", original.GetProperty("answer").GetString());
        Assert.Equal(5, original.GetProperty("evaluation").GetProperty("dimensions")[0].GetProperty("score").GetInt32());
        Assert.Equal("Old improved answer.", original.GetProperty("evaluation").GetProperty("improvedAnswer").GetString());

        await using var checkDb = Factory.CreateDbContext();
        var row = await checkDb.PracticeDrills.AsNoTracking().SingleAsync(item => item.Id == drillId, Ct);
        Assert.Contains("New evidence.", row.Evaluation);
        Assert.Equal("test-economy", row.ModelId);
        Assert.Equal("answer-eval-8", row.PromptVersion);
        Assert.Equal(0, await checkDb.SkillAssessments.CountAsync(Ct));
        Assert.Equal(1, await checkDb.AnswerEvaluations.CountAsync(Ct));
        Assert.Equal(1, await checkDb.Interviews.CountAsync(Ct));
        var call = Assert.Single(ai.Calls);
        Assert.StartsWith($"practice-drill:{drillId}:eval:{answerId:D}:gen:", call.OperationId);
        Assert.Null(call.InterviewId);
        var competency = await checkDb.ProfileCompetencies.AsNoTracking()
            .Include(item => item.Competency)
            .SingleAsync(item => item.CareerProfileVersionId == row.CareerProfileVersionId
                && item.Competency.CompetencyKey == row.CompetencyKey, Ct);
        var expectation = ProfileCompetencyGuidance.ExpectationFor(
            ProfileCompetencyGuidance.ParseLevelExpectations(competency.LevelExpectations),
            row.JudgedLevel);
        Assert.Contains($"Competency description: {competency.Competency.Description.Trim()}", call.UserContent);
        Assert.Contains($"Expected at {row.JudgedLevel}: {expectation}", call.UserContent);
        Assert.DoesNotContain("Hints provided before this answer:", call.UserContent);
        Assert.DoesNotContain("The candidate received the hints above", call.UserContent);
    }

    [Fact]
    public async Task Evaluation_ignores_malformed_profile_expectations_for_drill()
    {
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededTurn seeded;
        await using (var db = Factory.CreateDbContext())
        {
            seeded = await SeedGradedTurnAsync(db);
        }

        var drillId = await CreateDrillAsync(client, token, seeded);
        Guid versionId;
        string competencyKey;
        string originalExpectations;
        await using (var db = Factory.CreateDbContext())
        {
            var drill = await db.PracticeDrills.AsNoTracking().SingleAsync(item => item.Id == drillId, Ct);
            versionId = drill.CareerProfileVersionId;
            competencyKey = drill.CompetencyKey;
            originalExpectations = await db.ProfileCompetencies.AsNoTracking()
                .Where(item => item.CareerProfileVersionId == versionId
                    && item.Competency.CompetencyKey == competencyKey)
                .Select(item => item.LevelExpectations)
                .SingleAsync(Ct);
        }

        try
        {
            await using (var db = Factory.CreateDbContext())
            {
                await db.ProfileCompetencies
                    .Where(item => item.CareerProfileVersionId == versionId
                        && item.Competency.CompetencyKey == competencyKey)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(
                        item => item.LevelExpectations,
                        "[]"), Ct);
            }

            var answerId = Guid.NewGuid();
            var response = await ApiClient.SendAsync(
                client,
                HttpMethod.Post,
                $"/api/v1/practice-drills/{drillId}/answers",
                token,
                new { answerId = answerId.ToString(), text = "New answer." });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await ApiClient.ReadJson(response);
            Assert.Equal("evaluated", body.GetProperty("status").GetString());
            var call = Assert.Single(ai.Calls);
            Assert.Contains("Competency description:", call.UserContent);
            Assert.DoesNotContain("Expected at ", call.UserContent);
            await using var check = Factory.CreateDbContext();
            var row = await check.PracticeDrills.AsNoTracking().SingleAsync(item => item.Id == drillId, Ct);
            Assert.Equal("answer-eval-8", row.PromptVersion);
        }
        finally
        {
            await using var db = Factory.CreateDbContext();
            await db.ProfileCompetencies
                .Where(item => item.CareerProfileVersionId == versionId
                    && item.Competency.CompetencyKey == competencyKey)
                .ExecuteUpdateAsync(setters => setters.SetProperty(
                    item => item.LevelExpectations,
                    originalExpectations), Ct);
        }
    }

    [Fact]
    public async Task Replay_same_answer_id_returns_current_view_and_ignores_text()
    {
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededTurn seeded;
        await using (var db = Factory.CreateDbContext())
        {
            seeded = await SeedGradedTurnAsync(db);
        }
        var drillId = await CreateDrillAsync(client, token, seeded);
        var answerId = Guid.NewGuid();
        var answered = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/answers",
            token,
            new { answerId = answerId.ToString(), text = "New answer." });
        Assert.Equal(HttpStatusCode.OK, answered.StatusCode);
        var countBefore = ai.CallCount;

        var emptyReplay = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/answers",
            token,
            new { answerId = answerId.ToString(), text = "" });
        var changedReplay = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/answers",
            token,
            new { answerId = answerId.ToString(), text = "Changed text." });

        Assert.Equal(HttpStatusCode.OK, emptyReplay.StatusCode);
        Assert.Equal(HttpStatusCode.OK, changedReplay.StatusCode);
        var replayBody = await ApiClient.ReadJson(changedReplay);
        Assert.Equal("evaluated", replayBody.GetProperty("status").GetString());
        Assert.Equal("New answer.", replayBody.GetProperty("answer").GetString());
        Assert.Equal(countBefore, ai.CallCount);
    }

    [Fact]
    public async Task Different_answer_id_is_409_and_does_not_overwrite()
    {
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededTurn seeded;
        await using (var db = Factory.CreateDbContext())
        {
            seeded = await SeedGradedTurnAsync(db);
        }
        var drillId = await CreateDrillAsync(client, token, seeded);
        var answerId = Guid.NewGuid();
        await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/answers",
            token,
            new { answerId = answerId.ToString(), text = "New answer." });
        var countBefore = ai.CallCount;

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/answers",
            token,
            new { answerId = Guid.NewGuid().ToString(), text = "Another answer." });

        await AssertProblem(
            response,
            HttpStatusCode.Conflict,
            "PRACTICE_DRILL_ALREADY_ANSWERED",
            "This drill already has an answer.");
        Assert.Equal(countBefore, ai.CallCount);
        await using var checkDb = Factory.CreateDbContext();
        Assert.Equal("New answer.", (await checkDb.PracticeDrills.AsNoTracking().SingleAsync(row => row.Id == drillId, Ct)).Answer);
    }

    [Fact]
    public async Task Answer_validation_and_404_order()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededTurn seeded;
        await using (var db = Factory.CreateDbContext())
        {
            seeded = await SeedGradedTurnAsync(db);
        }
        var drillId = await CreateDrillAsync(client, token, seeded);

        var invalidId = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/answers",
            token,
            new { answerId = "not-a-guid", text = "Answer." });
        await AssertValidationAsync(invalidId, "answerId", "Provide an answer id.");

        var unknownDrill = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{Guid.NewGuid()}/answers",
            token,
            new { answerId = Guid.NewGuid().ToString(), text = " " });
        await AssertProblem(unknownDrill, HttpStatusCode.NotFound, "PRACTICE_DRILL_NOT_FOUND", "Practice drill not found.");

        var blank = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/answers",
            token,
            new { answerId = Guid.NewGuid().ToString(), text = "   " });
        await AssertValidationAsync(blank, "text", "Write between 1 and 20,000 characters.");

        var tooLong = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/answers",
            token,
            new { answerId = Guid.NewGuid().ToString(), text = new string('x', 20_001) });
        await AssertValidationAsync(tooLong, "text", "Write between 1 and 20,000 characters.");
        Assert.Equal(0, ai.CallCount);
    }

    [Fact]
    public async Task Failed_ai_keeps_answer_answered_and_retry_records_new_ledger_row()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage(), recordLedger: true);
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededTurn seeded;
        await using (var db = Factory.CreateDbContext())
        {
            seeded = await SeedGradedTurnAsync(db);
        }
        var drillId = await CreateDrillAsync(client, token, seeded);
        var answerId = Guid.NewGuid();
        ai.FailByOperation[FakeAiProvider.Operations.Eval] = new AiProviderUnavailableException();

        var failed = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/answers",
            token,
            new { answerId = answerId.ToString(), text = "New answer." });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        var answered = await ReadDrillAsync(client, drillId);
        Assert.Equal("answered", answered.GetProperty("status").GetString());
        Assert.Equal("New answer.", answered.GetProperty("answer").GetString());
        Assert.Equal(JsonValueKind.Null, answered.GetProperty("evaluation").ValueKind);
        AssertReadyOriginal(answered);
        Assert.Equal(1, ai.CallCount);

        var different = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/answers",
            token,
            new { answerId = Guid.NewGuid().ToString(), text = "Another answer." });
        await AssertProblem(
            different,
            HttpStatusCode.Conflict,
            "PRACTICE_DRILL_ALREADY_ANSWERED",
            "This drill already has an answer.");

        var prefix = $"practice-drill:{drillId}:eval:{answerId:D}:gen:";
        await using (var db = Factory.CreateDbContext())
        {
            Assert.Equal(1, await db.AiUsageLedger.CountAsync(row => row.OperationId.StartsWith(prefix), Ct));
        }

        ai.FailByOperation.Remove(FakeAiProvider.Operations.Eval);
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        var retried = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/evaluate",
            token,
            null);

        Assert.Equal(HttpStatusCode.OK, retried.StatusCode);
        var retriedBody = await ApiClient.ReadJson(retried);
        Assert.Equal("evaluated", retriedBody.GetProperty("status").GetString());
        Assert.Equal("New improved answer.", retriedBody.GetProperty("evaluation").GetProperty("improvedAnswer").GetString());
        Assert.Equal(2, ai.CallCount);
        await using var check = Factory.CreateDbContext();
        var rows = await check.AiUsageLedger
            .AsNoTracking()
            .Where(row => row.OperationId.StartsWith(prefix))
            .Select(row => row.OperationId)
            .ToListAsync(Ct);
        Assert.Equal(2, rows.Count);
        Assert.Equal(2, rows.Distinct().Count());
    }

    [Fact]
    public async Task Zero_usable_dimensions_is_502_and_leaves_answered()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededTurn seeded;
        await using (var db = Factory.CreateDbContext())
        {
            seeded = await SeedGradedTurnAsync(db);
        }
        var drillId = await CreateDrillAsync(client, token, seeded);
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => new EvaluationModel(
            [new EvaluationDimensionModel("bogus", null, 8m, true, "x")],
            [],
            [],
            "x",
            null);

        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/answers",
            token,
            new { answerId = Guid.NewGuid().ToString(), text = "New answer." });

        await AssertProblem(
            response,
            HttpStatusCode.BadGateway,
            "AI_OUTPUT_INVALID",
            "The AI provider returned output that could not be used.");
        var answered = await ReadDrillAsync(client, drillId);
        Assert.Equal("answered", answered.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, answered.GetProperty("evaluation").ValueKind);

        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        var retry = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/evaluate",
            token,
            null);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal("evaluated", (await ApiClient.ReadJson(retry)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Evaluate_ready_is_409_and_evaluated_is_idempotent()
    {
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededTurn seeded;
        await using (var db = Factory.CreateDbContext())
        {
            seeded = await SeedGradedTurnAsync(db);
        }
        var drillId = await CreateDrillAsync(client, token, seeded);

        var unknownEvaluate = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{Guid.NewGuid()}/evaluate",
            token,
            null);
        await AssertProblem(
            unknownEvaluate,
            HttpStatusCode.NotFound,
            "PRACTICE_DRILL_NOT_FOUND",
            "Practice drill not found.");

        var readyEvaluate = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/evaluate",
            token,
            null);
        await AssertProblem(
            readyEvaluate,
            HttpStatusCode.Conflict,
            "PRACTICE_DRILL_NOT_ANSWERED",
            "Answer this question before evaluating.");
        Assert.Equal(0, ai.CallCount);

        await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/answers",
            token,
            new { answerId = Guid.NewGuid().ToString(), text = "New answer." });
        Assert.Equal(1, ai.CallCount);
        var evaluated = await ApiClient.ReadJson(
            await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/practice-drills/{drillId}/evaluate", token, null));
        var again = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/practice-drills/{drillId}/evaluate", token, null);

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        var againBody = await ApiClient.ReadJson(again);
        Assert.Equal("evaluated", againBody.GetProperty("status").GetString());
        Assert.Equal(
            evaluated.GetProperty("evaluation").GetProperty("improvedAnswer").GetString(),
            againBody.GetProperty("evaluation").GetProperty("improvedAnswer").GetString());
        Assert.Equal(1, ai.CallCount);
    }

    [Fact]
    public async Task Concurrent_answers_with_different_ids_one_wins_one_409_one_ai_call()
    {
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededTurn seeded;
        await using (var db = Factory.CreateDbContext())
        {
            seeded = await SeedGradedTurnAsync(db);
        }
        var drillId = await CreateDrillAsync(client, token, seeded);

        var first = ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/answers",
            token,
            new { answerId = Guid.NewGuid().ToString(), text = "First answer." });
        var second = ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/answers",
            token,
            new { answerId = Guid.NewGuid().ToString(), text = "Second answer." });
        var responses = await Task.WhenAll(first, second);

        var winner = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        var loser = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        await AssertProblem(
            loser,
            HttpStatusCode.Conflict,
            "PRACTICE_DRILL_ALREADY_ANSWERED",
            "This drill already has an answer.");
        var winnerBody = await ApiClient.ReadJson(winner);
        Assert.Equal(1, ai.CallCount);
        await using var checkDb = Factory.CreateDbContext();
        Assert.Equal(
            winnerBody.GetProperty("answer").GetString(),
            (await checkDb.PracticeDrills.AsNoTracking().SingleAsync(row => row.Id == drillId, Ct)).Answer);
    }

    [Fact]
    public async Task Concurrent_evaluate_calls_run_one_ai_and_return_evaluated_view()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededTurn seeded;
        await using (var db = Factory.CreateDbContext())
        {
            seeded = await SeedGradedTurnAsync(db);
        }
        var drillId = await CreateDrillAsync(client, token, seeded);
        ai.FailByOperation[FakeAiProvider.Operations.Eval] = new AiProviderUnavailableException();
        var failed = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/answers",
            token,
            new { answerId = Guid.NewGuid().ToString(), text = "New answer." });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);

        ai.FailByOperation.Remove(FakeAiProvider.Operations.Eval);
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        var callsBefore = ai.CallCount;
        ai.BeforeOperation = operation =>
            operation == FakeAiProvider.Operations.Eval ? Task.Delay(150) : Task.CompletedTask;
        var first = ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/evaluate",
            token,
            null);
        var second = ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/evaluate",
            token,
            null);
        var responses = await Task.WhenAll(first, second);

        foreach (var response in responses)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = await ApiClient.ReadJson(response);
            Assert.Equal("evaluated", body.GetProperty("status").GetString());
            Assert.Equal("New improved answer.", body.GetProperty("evaluation").GetProperty("improvedAnswer").GetString());
        }
        Assert.Equal(callsBefore + 1, ai.CallCount);
        ai.BeforeOperation = null;
    }

    [Fact]
    public async Task Deleting_source_interview_cascades_drills()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededTurn seeded;
        await using (var db = Factory.CreateDbContext())
        {
            seeded = await SeedGradedTurnAsync(db);
        }
        var drillId = await CreateDrillAsync(client, token, seeded);

        var deleted = await ApiClient.SendAsync(
            client,
            HttpMethod.Delete,
            $"/api/v1/interviews/{seeded.InterviewId}",
            token,
            null);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await using (var db = Factory.CreateDbContext())
        {
            Assert.Equal(0, await db.PracticeDrills.CountAsync(Ct));
        }
        var read = await client.GetAsync($"/api/v1/practice-drills/{drillId}", Ct);
        await AssertProblem(read, HttpStatusCode.NotFound, "PRACTICE_DRILL_NOT_FOUND", "Practice drill not found.");
    }

    [Fact]
    public async Task Delete_all_removes_practice_drills()
    {
        var ai = new FakeAiProvider();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededTurn seeded;
        await using (var db = Factory.CreateDbContext())
        {
            seeded = await SeedGradedTurnAsync(db);
        }
        var drillId = await CreateDrillAsync(client, token, seeded);
        Assert.NotEqual(Guid.Empty, drillId);

        using var user = InterviewCoach.IntegrationTests.Infrastructure.ApiFactory.UserScope(InterviewCoach.Infrastructure.Persistence.AppDbContext.LegacyOwnerId);
        using var scope = host.Services.CreateScope();
        var deletion = scope.ServiceProvider.GetRequiredService<DeletionService>();
        var outcome = await deletion.DeleteAllAsync(Ct);

        Assert.IsType<DocumentOutcome<bool>.Ok>(outcome);
        await using var check = Factory.CreateDbContext();
        Assert.Equal(0, await check.PracticeDrills.CountAsync(Ct));
    }

    [Fact]
    public async Task Drills_are_absent_from_history_progress_and_reservations()
    {
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededTurn seeded;
        await using (var db = Factory.CreateDbContext())
        {
            seeded = await SeedGradedTurnAsync(db);
        }
        var drillId = await CreateDrillAsync(client, token, seeded);
        var answered = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/answers",
            token,
            new { answerId = Guid.NewGuid().ToString(), text = "New answer." });
        Assert.Equal(HttpStatusCode.OK, answered.StatusCode);

        var progress = await client.GetAsync(
            $"/api/v1/progress/overview?careerProfileKey={Uri.EscapeDataString(seeded.ProfileKey)}",
            Ct);
        Assert.Equal(HttpStatusCode.OK, progress.StatusCode);
        var progressBody = await ApiClient.ReadJson(progress);
        Assert.Equal(0, progressBody.GetProperty("completedReportCount").GetInt32());
        var list = await ApiClient.ReadJson(await client.GetAsync("/api/v1/interviews", Ct));
        Assert.Equal(1, list.GetArrayLength());
        await using var check = Factory.CreateDbContext();
        Assert.Equal(1, await check.Interviews.CountAsync(Ct));
        Assert.Equal(1, await check.PracticeDrills.CountAsync(Ct));
        Assert.Equal(0, await check.AiUsageLedger.CountAsync(row => row.TaskAlias == "interview.reservation", Ct));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_behavioral_drill_returns_a_star_unless_the_source_was_a_follow_up(bool isFollowUp)
    {
        var ai = new FakeAiProvider();
        var part = new StarPartModel("clear", "Evidence.");
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel() with
        {
            Star = new StarModel(part, part, part, part, "own", true),
        };
        using var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededTurn seeded;
        await using (var db = Factory.CreateDbContext())
        {
            seeded = await SeedGradedTurnAsync(db, competencyKeyOverride: "behavioral.conflict");
            var turn = await db.InterviewTurns.SingleAsync(row => row.Id == seeded.TurnId, Ct);
            turn.QuestionType = "behavioral";
            turn.IsFollowUp = isFollowUp;
            if (!isFollowUp)
            {
                var evaluation = await db.AnswerEvaluations.SingleAsync(row => row.TurnId == seeded.TurnId, Ct);
                evaluation.Scores = evaluation.Scores.Trim()[..^1]
                    + ""","star":{"situation":{"rating":"weak","evidence":""},"task":{"rating":"weak","evidence":""},"action":{"rating":"weak","evidence":""},"result":{"rating":"weak","evidence":""},"ownership":null,"measurableResult":null,"completeness":2.0}}""";
            }

            await db.SaveChangesAsync(Ct);
        }

        var drillId = await CreateDrillAsync(client, token, seeded);
        var response = await ApiClient.SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/practice-drills/{drillId}/answers",
            token,
            new { answerId = Guid.NewGuid().ToString(), text = "An example." });

        var body = await ApiClient.ReadJson(response);
        var star = body.GetProperty("evaluation").GetProperty("star");
        var original = body.GetProperty("original").GetProperty("evaluation").GetProperty("star");
        if (isFollowUp)
        {
            Assert.Equal(JsonValueKind.Null, star.ValueKind);
            Assert.Equal(JsonValueKind.Null, original.ValueKind);
        }
        else
        {
            Assert.Equal(4m, star.GetProperty("completeness").GetDecimal());
            Assert.Equal(2m, original.GetProperty("completeness").GetDecimal());
        }
    }

    [Theory]
    [InlineData("behavioral.conflict", "Behavioral: conflict")]
    [InlineData("behavioral.introduction", "Introduction")]
    public async Task A_drill_from_a_behavioral_turn_shows_its_display_name(string competencyKey, string expected)
    {
        using var host = Factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        SeededTurn seeded;
        await using (var db = Factory.CreateDbContext())
        {
            seeded = await SeedGradedTurnAsync(db, competencyKeyOverride: competencyKey);
        }

        var drill = await ReadDrillAsync(client, await CreateDrillAsync(client, token, seeded));

        Assert.Equal(expected, drill.GetProperty("competencyDisplayName").GetString());
    }

    private static EvaluationModel EvalModel() => new(
        [new EvaluationDimensionModel("technical_accuracy", null, 8m, true, "New evidence.")],
        ["Clearer"],
        ["Still vague"],
        "New improved answer.",
        null);

    private static async Task<Guid> CreateDrillAsync(HttpClient client, string token, SeededTurn seeded)
    {
        var response = await ApiClient.SendAsync(client, HttpMethod.Post, PathFor(seeded), token, null);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ApiClient.ReadJson(response)).GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> ReadDrillAsync(HttpClient client, Guid drillId)
    {
        var response = await client.GetAsync($"/api/v1/practice-drills/{drillId}", Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ApiClient.ReadJson(response);
    }

    private static async Task AssertValidationAsync(HttpResponseMessage response, string field, string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        var messages = body.GetProperty("errors").GetProperty(field)
            .EnumerateArray()
            .Select(value => value.GetString() ?? string.Empty)
            .ToList();
        Assert.Contains(message, messages);
    }

    private static string PathFor(SeededTurn seeded) =>
        $"/api/v1/interviews/{seeded.InterviewId}/turns/{seeded.TurnId}/practice-drills";

    private static async Task AssertProblem(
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

    // Before evaluation the first answer and its feedback are visible; its stronger answer is not.
    private static void AssertReadyOriginal(JsonElement drill)
    {
        var original = drill.GetProperty("original");
        Assert.Equal(JsonValueKind.Object, original.ValueKind);
        Assert.Equal("Old answer.", original.GetProperty("answer").GetString());
        var evaluation = original.GetProperty("evaluation");
        Assert.Equal("Old weakness", evaluation.GetProperty("weaknesses")[0].GetString());
        Assert.Equal(5, evaluation.GetProperty("dimensions")[0].GetProperty("score").GetInt32());
        Assert.Equal(string.Empty, evaluation.GetProperty("improvedAnswer").GetString());
    }

    private static async Task<SeededTurn> SeedGradedTurnAsync(
        AppDbContext db,
        string interviewStatus = InterviewStatuses.Ended,
        bool withAnswer = true,
        bool withEvaluation = true,
        string targetRoleTitle = "Engineer",
        string? competencyKeyOverride = null)
    {
        var interview = await SeedInterviewAsync(db, interviewStatus);
        if (interview.TargetRoleTitle != targetRoleTitle)
        {
            interview.TargetRoleTitle = targetRoleTitle;
            await db.SaveChangesAsync(Ct);
        }

        var profile = await db.CareerProfiles.AsNoTracking()
            .SingleAsync(row => row.Id == interview.CareerProfileId, Ct);
        var profileDisplayName = await db.CareerProfileVersions.AsNoTracking()
            .Where(row => row.Id == interview.CareerProfileVersionId)
            .Select(row => row.DisplayName)
            .SingleAsync(Ct);
        var profileVersionNumber = await db.CareerProfileVersions.AsNoTracking()
            .Where(row => row.Id == interview.CareerProfileVersionId)
            .Select(row => row.VersionNumber)
            .SingleAsync(Ct);
        var mapped = await (
            from profileCompetency in db.ProfileCompetencies.AsNoTracking()
            join competency in db.CareerCompetencies.AsNoTracking()
                on profileCompetency.CompetencyId equals competency.Id
            where profileCompetency.CareerProfileVersionId == interview.CareerProfileVersionId
            orderby profileCompetency.SortOrder
            select new { competency.CompetencyKey, competency.DisplayName }).FirstAsync(Ct);
        var competencyKey = competencyKeyOverride ?? mapped.CompetencyKey;
        var competencyDisplayName = competencyKeyOverride is null ? mapped.DisplayName : competencyKey;
        var now = DateTimeOffset.UtcNow;
        var turn = new InterviewTurn
        {
            Id = Guid.NewGuid(),
            InterviewId = interview.Id,
            Sequence = 1,
            Question = "How do you prevent deadlocks?",
            Answer = withAnswer ? "Old answer." : null,
            AnswerId = withAnswer ? Guid.NewGuid() : null,
            AnsweredAt = withAnswer ? now : null,
            CompetencyKey = competencyKey,
            QuestionType = "concept",
            CreatedAt = now,
        };
        db.InterviewTurns.Add(turn);
        if (withEvaluation)
        {
            db.AnswerEvaluations.Add(new AnswerEvaluation
            {
                Id = Guid.NewGuid(),
                InterviewId = interview.Id,
                TurnId = turn.Id,
                JudgedLevel = "mid",
                RubricVersion = interview.RubricVersion,
                Scores = """
                    {"dimensions":[{"key":"technical_accuracy","displayName":"Technical Accuracy","score":5,"assessed":true,"evidence":"Old evidence."}],"strengths":["Old strength"],"weaknesses":["Old weakness"],"improvedAnswer":"Old improved answer."}
                    """,
                Directive = """{"type":"none"}""",
                ModelId = "test-reasoning",
                PromptVersion = "answer-eval-3",
                CreatedAt = now,
                UpdatedAt = now,
            });
        }

        await db.SaveChangesAsync(Ct);
        return new SeededTurn(
            interview.Id,
            turn.Id,
            profile.ProfileKey,
            profileDisplayName,
            profileVersionNumber,
            competencyKey,
            competencyDisplayName);
    }

    private sealed record SeededTurn(
        Guid InterviewId,
        Guid TurnId,
        string ProfileKey,
        string ProfileDisplayName,
        int ProfileVersionNumber,
        string CompetencyKey,
        string CompetencyDisplayName);
}

