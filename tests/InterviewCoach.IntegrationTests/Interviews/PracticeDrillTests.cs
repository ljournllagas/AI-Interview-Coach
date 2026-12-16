using System.Net;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Interviews;

[Collection("api")]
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
        string competencyKey;
        string competencyDisplayName;
        await using (var db = Factory.CreateDbContext())
        {
            var seeded = await SeedGradedTurnAsync(db);
            interviewId = seeded.InterviewId;
            turnId = seeded.TurnId;
            profileKey = seeded.ProfileKey;
            profileDisplayName = seeded.ProfileDisplayName;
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
        Assert.Equal(competencyKey, body.GetProperty("competencyKey").GetString());
        Assert.Equal(competencyDisplayName, body.GetProperty("competencyDisplayName").GetString());
        Assert.Equal("How do you prevent deadlocks?", body.GetProperty("question").GetString());
        Assert.Equal("concept", body.GetProperty("questionType").GetString());
        Assert.Equal("mid", body.GetProperty("targetLevel").GetString());
        Assert.Equal("mid", body.GetProperty("judgedLevel").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, body.GetProperty("answer").ValueKind);
        Assert.Equal(System.Text.Json.JsonValueKind.Null, body.GetProperty("answerId").ValueKind);
        Assert.Equal(System.Text.Json.JsonValueKind.Null, body.GetProperty("evaluation").ValueKind);
        Assert.Equal(System.Text.Json.JsonValueKind.Null, body.GetProperty("original").ValueKind);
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
        Assert.Equal(System.Text.Json.JsonValueKind.Null, readBody.GetProperty("original").ValueKind);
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
                $"UPDATE app_settings SET ai_consent_at = now(), ai_consent_version = '2026-12-10', ai_consent_withdrawn_at = NULL",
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
            $"UPDATE app_settings SET ai_consent_at = now(), ai_consent_version = '2026-12-10', ai_consent_withdrawn_at = NULL",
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
            competencyKey,
            competencyDisplayName);
    }

    private sealed record SeededTurn(
        Guid InterviewId,
        Guid TurnId,
        string ProfileKey,
        string ProfileDisplayName,
        string CompetencyKey,
        string CompetencyDisplayName);
}
