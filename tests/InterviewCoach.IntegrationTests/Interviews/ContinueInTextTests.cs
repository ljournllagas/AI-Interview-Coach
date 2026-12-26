using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Interviews;

[Collection("api-voice")]
public sealed class ContinueInTextTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private const string ProfileKey = "dotnet-backend-engineer";

    [Fact]
    public async Task No_turn_generates_opening_and_flips_to_text()
    {
        var ai = TurnAi();
        var (client, token, id) = await ActiveVoiceAsync(ai);

        var response = await Continue(client, token, id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("text", body.GetProperty("interview").GetProperty("channel").GetString());
        Assert.Equal(1, ai.Calls.Count(call => call.OperationId.Contains(":turn:")));

        await using var db = Factory.CreateDbContext();
        var row = await db.Interviews.AsNoTracking().SingleAsync(r => r.Id == id, Ct);
        Assert.Equal(InterviewChannels.Text, row.Channel);
        var turn = await db.InterviewTurns.AsNoTracking().SingleAsync(t => t.InterviewId == id, Ct);
        Assert.Equal(1, turn.Sequence);
        Assert.Equal("Opening question?", turn.Question);
    }

    [Fact]
    public async Task Answered_newest_turn_generates_next_and_flips()
    {
        var ai = TurnAi();
        var (client, token, id) = await ActiveVoiceAsync(ai);
        await PostSegments(client, token, id,
            Seg("output", 1, 1, "Voice question?", final: true),
            Seg("input", 1, 1, "Voice answer.", final: true));

        var response = await Continue(client, token, id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = Factory.CreateDbContext();
        var row = await db.Interviews.AsNoTracking().SingleAsync(r => r.Id == id, Ct);
        Assert.Equal(InterviewChannels.Text, row.Channel);
        var turns = await db.InterviewTurns.AsNoTracking().Where(t => t.InterviewId == id)
            .OrderBy(t => t.Sequence).ToListAsync(Ct);
        Assert.Equal(2, turns.Count);
        Assert.Equal("Voice question?", turns[0].Question);
        Assert.Equal("live_voice", turns[0].QuestionType);
        Assert.Equal("Opening question?", turns[1].Question);
    }

    [Fact]
    public async Task Unanswered_newest_turn_flips_without_ai_call_or_new_turn()
    {
        var ai = TurnAi();
        var (client, token, id) = await ActiveVoiceAsync(ai);
        await PostSegments(client, token, id, Seg("output", 1, 1, "Voice question?", final: true));
        var callsBefore = ai.Calls.Count;

        var response = await Continue(client, token, id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(callsBefore, ai.Calls.Count);
        await using var db = Factory.CreateDbContext();
        Assert.Equal(InterviewChannels.Text, (await db.Interviews.AsNoTracking().SingleAsync(r => r.Id == id, Ct)).Channel);
        Assert.Equal(1, await db.InterviewTurns.CountAsync(t => t.InterviewId == id, Ct));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Continue_after_the_closing_answer_ends_the_interview(bool laterVoiceTurn)
    {
        var ai = TurnAi();
        var (client, token, id) = await ActiveVoiceAsync(ai);
        await using (var db = Factory.CreateDbContext())
        {
            var now = DateTimeOffset.UtcNow;
            db.InterviewTurns.Add(new InterviewTurn
            {
                Id = Guid.NewGuid(),
                InterviewId = id,
                Sequence = 1,
                CompetencyKey = BehavioralThemes.ClosingKey,
                QuestionType = "behavioral",
                Question = BehavioralThemes.ClosingQuestion,
                Answer = "My questions.",
                CreatedAt = now,
                AnsweredAt = now,
            });
            if (laterVoiceTurn)
            {
                db.InterviewTurns.Add(new InterviewTurn
                {
                    Id = Guid.NewGuid(),
                    InterviewId = id,
                    Sequence = 2,
                    CompetencyKey = "dotnet.language-runtime",
                    QuestionType = "live_voice",
                    Question = "Thank you.",
                    CreatedAt = now,
                });
            }

            await db.SaveChangesAsync(Ct);
        }

        var response = await Continue(client, token, id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.True(body.GetProperty("ended").GetBoolean());
        Assert.DoesNotContain(ai.Calls, call => call.OperationId.Contains(":turn:"));
        await using var check = Factory.CreateDbContext();
        Assert.Equal(laterVoiceTurn ? 2 : 1, await check.InterviewTurns.CountAsync(t => t.InterviewId == id, Ct));
    }

    [Fact]
    public async Task Ai_failure_keeps_voice_and_retry_succeeds()
    {
        var ai = TurnAi();
        var (client, token, id) = await ActiveVoiceAsync(ai);
        ai.Fail = new AiProviderUnavailableException();

        var failed = await Continue(client, token, id);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        await using (var db = Factory.CreateDbContext())
        {
            var row = await db.Interviews.AsNoTracking().SingleAsync(r => r.Id == id, Ct);
            Assert.Equal(InterviewChannels.Voice, row.Channel);
            Assert.False(await db.InterviewTurns.AnyAsync(t => t.InterviewId == id, Ct));
        }

        ai.Fail = null;
        var retried = await Continue(client, token, id);
        Assert.Equal(HttpStatusCode.OK, retried.StatusCode);
        await using var check = Factory.CreateDbContext();
        Assert.Equal(InterviewChannels.Text, (await check.Interviews.AsNoTracking().SingleAsync(r => r.Id == id, Ct)).Channel);
        Assert.True(await check.InterviewTurns.AnyAsync(t => t.InterviewId == id, Ct));
    }

    [Fact]
    public async Task Text_channel_is_409_already_text()
    {
        var id = await CreateTextActiveAsync();
        var ai = TurnAi();
        var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);

        var response = await Continue(client, token, id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("This interview is already a text interview.", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Paused_voice_is_409_not_active()
    {
        var (client, token, id) = await ActiveVoiceAsync(TurnAi());
        var paused = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/pause", token, null);
        Assert.Equal(HttpStatusCode.OK, paused.StatusCode);

        var response = await Continue(client, token, id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("This interview isn't active.", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Unauthenticated_is_401_and_without_antiforgery_is_400()
    {
        var (client, _, id) = await ActiveVoiceAsync(TurnAi());
        var host = Factory.WithConfig();

        var anon = host.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsync($"/api/v1/interviews/{id}/continue-in-text", null, Ct)).StatusCode);

        var (signedIn, token) = await ApiClient.SignedInAsync(host);
        _ = token;
        Assert.Equal(HttpStatusCode.BadRequest, (await signedIn.PostAsync($"/api/v1/interviews/{id}/continue-in-text", null, Ct)).StatusCode);
        _ = client;
    }

    [Fact]
    public async Task Transcript_still_returns_voice_turns_after_continue()
    {
        var (client, token, id) = await ActiveVoiceAsync(TurnAi());
        await PostSegments(client, token, id,
            Seg("output", 1, 1, "Voice question?", final: true),
            Seg("input", 1, 1, "Voice answer.", final: true));
        await Continue(client, token, id);

        var response = await client.GetAsync($"/api/v1/interviews/{id}/transcript", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        var turns = body.GetProperty("turns");
        Assert.Equal(2, turns.GetArrayLength());
        Assert.Equal("live_voice", turns[0].GetProperty("questionType").GetString());
    }

    [Fact]
    public async Task Non_unique_store_failure_surfaces_as_a_server_error_without_flipping()
    {
        var ai = TurnAi();
        ai.Respond = _ => new InterviewCoach.Infrastructure.Interviews.TurnModel(RejectedQuestion, false, "concept");
        var (client, token, id) = await ActiveVoiceAsync(ai);
        await InstallRejectingTriggerAsync();

        HttpResponseMessage response;
        try
        {
            response = await Continue(client, token, id);
        }
        finally
        {
            await DropRejectingTriggerAsync();
        }

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal("INTERNAL_ERROR", body.GetProperty("code").GetString());
        Assert.Equal("Something went wrong. Try again.", body.GetProperty("detail").GetString());

        await using var db = Factory.CreateDbContext();
        var row = await db.Interviews.AsNoTracking().SingleAsync(r => r.Id == id, Ct);
        Assert.Equal(InterviewChannels.Voice, row.Channel);
        Assert.False(await db.InterviewTurns.AnyAsync(t => t.InterviewId == id, Ct));
    }

    private const string RejectedQuestion = "Rejected question?";

    // A non-unique constraint failure at save time, so the narrow unique-violation catch is exercised.
    private async Task InstallRejectingTriggerAsync()
    {
        await using var db = Factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"""
            CREATE OR REPLACE FUNCTION reject_answer_turn() RETURNS trigger AS $$
            BEGIN
                IF NEW.question = 'Rejected question?' THEN
                    RAISE EXCEPTION 'turn insert rejected' USING ERRCODE = '23514';
                END IF;
                RETURN NEW;
            END;
            $$ LANGUAGE plpgsql;
            CREATE OR REPLACE TRIGGER reject_answer_turn_trigger
                BEFORE INSERT ON interview_turns
                FOR EACH ROW EXECUTE FUNCTION reject_answer_turn();
            """,
            Ct);
    }

    private async Task DropRejectingTriggerAsync()
    {
        await using var db = Factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"""
            DROP TRIGGER IF EXISTS reject_answer_turn_trigger ON interview_turns;
            DROP FUNCTION IF EXISTS reject_answer_turn();
            """,
            Ct);
    }

    private static FakeAiProvider TurnAi()
    {
        var ai = new FakeAiProvider
        {
            Respond = _ => new InterviewCoach.Infrastructure.Interviews.TurnModel("Opening question?", false, "concept"),
        };
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => new EvaluationModel(
            [new EvaluationDimensionModel("technical_accuracy", "Model Name", 8m, true, "evidence")],
            ["a strength"], ["a weakness"], "a better answer",
            new EvaluationDirectiveModel(EvaluationDirectiveTypes.None, null, null));
        return ai;
    }

    private async Task<(HttpClient Client, string Token, Guid Id)> ActiveVoiceAsync(FakeAiProvider ai)
    {
        await using (var db = Factory.CreateDbContext())
        {
            var settings = await db.AppSettings.SingleAsync(Ct);
            settings.VoiceConsentAt = DateTimeOffset.UtcNow;
            settings.VoiceConsentVersion = "2026-12-19-user-keys";
            settings.VoiceConsentWithdrawnAt = null;
            await db.SaveChangesAsync(Ct);
        }

        // Not disposed: the returned client must outlive this helper.
        var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/interviews", token, new
        {
            careerProfileKey = ProfileKey,
            targetLevel = "junior",
            mode = "interview",
            channel = "voice",
            durationLimitMinutes = 30,
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await ApiClient.ReadJson(created)).GetProperty("interview").GetProperty("id").GetGuid();
        var started = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/start", token, null);
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        return (client, token, id);
    }

    private async Task<Guid> CreateTextActiveAsync()
    {
        var ai = TurnAi();
        var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/interviews", token, new
        {
            careerProfileKey = ProfileKey,
            targetLevel = "junior",
            mode = "interview",
            channel = "text",
            durationLimitMinutes = 30,
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await ApiClient.ReadJson(created)).GetProperty("interview").GetProperty("id").GetGuid();
        var started = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/start", token, null);
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        return id;
    }

    private static Task<HttpResponseMessage> Continue(HttpClient client, string token, Guid id) =>
        ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/continue-in-text", token, null);

    private static async Task<HttpResponseMessage> PostSegments(
        HttpClient client, string token, Guid id, params Dictionary<string, object?>[] segments) =>
        await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/interviews/{id}/transcript-segments", token,
            new Dictionary<string, object?> { ["segments"] = segments });

    private static Dictionary<string, object?> Seg(string direction, int turnIndex, int sequence, string text, bool final) => new()
    {
        ["segmentId"] = Guid.NewGuid().ToString(),
        ["turnIndex"] = turnIndex,
        ["direction"] = direction,
        ["sequence"] = sequence,
        ["text"] = text,
        ["final"] = final,
    };
}

