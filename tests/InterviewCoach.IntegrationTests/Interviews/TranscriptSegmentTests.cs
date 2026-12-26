using System.Net;
using System.Text.Json;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Interviews;

[Collection("api-voice")]
public sealed class TranscriptSegmentTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private const string ProfileKey = "dotnet-backend-engineer";
    private const string PrivateNote = "a private directive note that must never leak";

    [Fact]
    public async Task Happy_path_creates_turn_with_joined_question()
    {
        var (client, token, id) = await ActiveVoiceAsync(new FakeAiProvider());
        var batch = Batch(Seg("output", 1, 1, "Tell me about caching.", final: true));

        var response = await PostSegments(client, token, id, batch);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = Factory.CreateDbContext();
        var turn = await db.InterviewTurns.AsNoTracking().SingleAsync(t => t.InterviewId == id, Ct);
        Assert.Equal(1, turn.Sequence);
        Assert.Equal("Tell me about caching.", turn.Question);
        Assert.Equal("live_voice", turn.QuestionType);
        Assert.False(turn.IsFollowUp);
        Assert.Null(turn.Answer);
    }

    [Fact]
    public async Task Second_batch_attaches_answer_and_marks_answered()
    {
        var (client, token, id) = await ActiveVoiceAsync(new FakeAiProvider());
        await PostSegments(client, token, id, Batch(Seg("output", 1, 1, "Question one?", final: true)));
        var answerSegment = Seg("input", 1, 1, "My answer.", final: true);

        var response = await PostSegments(client, token, id, Batch(answerSegment));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = Factory.CreateDbContext();
        var turn = await db.InterviewTurns.AsNoTracking().SingleAsync(t => t.InterviewId == id, Ct);
        Assert.Equal("My answer.", turn.Answer);
        Assert.NotNull(turn.AnsweredAt);
        Assert.Equal(Guid.Parse(answerSegment["segmentId"]!.ToString()!), turn.AnswerId);
    }

    [Fact]
    public async Task Answer_over_twenty_thousand_is_truncated_not_rejected()
    {
        var (client, token, id) = await ActiveVoiceAsync(new FakeAiProvider());
        await PostSegments(client, token, id, Batch(Seg("output", 1, 1, "Question?", final: true)));
        var segments = Enumerable.Range(1, 6)
            .Select(sequence => Seg("input", 1, sequence, new string('a', 4000), final: true))
            .ToList();

        var response = await PostSegments(client, token, id, Batch(segments.ToArray()));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = Factory.CreateDbContext();
        var turn = await db.InterviewTurns.AsNoTracking().SingleAsync(t => t.InterviewId == id, Ct);
        Assert.Equal(20_000, turn.Answer!.Length);
    }

    [Fact]
    public async Task Replayed_batch_is_idempotent()
    {
        var (client, token, id) = await ActiveVoiceAsync(new FakeAiProvider());
        var batch = Batch(
            Seg("output", 1, 1, "Question?", final: true),
            Seg("input", 1, 1, "Answer.", final: true));

        Assert.Equal(HttpStatusCode.OK, (await PostSegments(client, token, id, batch)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PostSegments(client, token, id, batch)).StatusCode);

        await using var db = Factory.CreateDbContext();
        Assert.Equal(1, await db.InterviewTurns.CountAsync(t => t.InterviewId == id, Ct));
        Assert.Equal(2, await db.TranscriptSegments.CountAsync(s => s.InterviewId == id, Ct));
    }

    [Fact]
    public async Task Append_racing_committed_pause_returns_409_and_writes_nothing()
    {
        var (client, token, id) = await ActiveVoiceAsync(new FakeAiProvider());
        var batch = Batch(Seg("output", 1, 1, "Racing question?", final: true));

        await using var db = Factory.CreateDbContext();
        await using var transaction = await db.Database.BeginTransactionAsync(Ct);
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM interviews WHERE id = {id} FOR UPDATE", Ct);
        var append = PostSegments(client, token, id, batch);
        await Task.Delay(1000, Ct);
        await db.Database.ExecuteSqlAsync($"UPDATE interviews SET status = 'paused' WHERE id = {id}", Ct);
        await transaction.CommitAsync(Ct);

        var response = await append;

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("This interview isn't active.", await response.Content.ReadAsStringAsync(Ct));
        await using var check = Factory.CreateDbContext();
        Assert.False(await check.TranscriptSegments.AnyAsync(s => s.InterviewId == id, Ct));
        Assert.False(await check.InterviewTurns.AnyAsync(t => t.InterviewId == id, Ct));
    }

    [Fact]
    public async Task Concurrent_duplicate_batches_both_succeed_idempotently()
    {
        var (client, token, id) = await ActiveVoiceAsync(new FakeAiProvider());
        var batch = Batch(Seg("output", 1, 1, "Question?", final: true));

        var results = await Task.WhenAll(
            PostSegments(client, token, id, batch),
            PostSegments(client, token, id, batch));

        Assert.All(results, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        await using var db = Factory.CreateDbContext();
        Assert.Equal(1, await db.TranscriptSegments.CountAsync(s => s.InterviewId == id, Ct));
        Assert.Equal(1, await db.InterviewTurns.CountAsync(t => t.InterviewId == id, Ct));
    }

    [Fact]
    public async Task Replayed_partial_after_final_does_not_downgrade()
    {
        var (client, token, id) = await ActiveVoiceAsync(new FakeAiProvider());
        var segment = Seg("output", 1, 1, "Final wording.", final: true);
        await PostSegments(client, token, id, Batch(segment));

        var partial = new Dictionary<string, object?>
        {
            ["segmentId"] = segment["segmentId"],
            ["turnIndex"] = 1,
            ["direction"] = "output",
            ["sequence"] = 1,
            ["text"] = "Partial",
            ["final"] = false,
        };
        var response = await PostSegments(client, token, id, Batch(partial));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = Factory.CreateDbContext();
        var row = await db.TranscriptSegments.AsNoTracking().SingleAsync(s => s.InterviewId == id, Ct);
        Assert.True(row.IsFinal);
        Assert.Equal("Final wording.", row.Text);
    }

    [Fact]
    public async Task Reused_segment_id_with_different_turn_is_400()
    {
        var (client, token, id) = await ActiveVoiceAsync(new FakeAiProvider());
        var segment = Seg("output", 1, 1, "Question?", final: false);
        await PostSegments(client, token, id, Batch(segment));

        var changed = new Dictionary<string, object?>
        {
            ["segmentId"] = segment["segmentId"],
            ["turnIndex"] = 2,
            ["direction"] = "output",
            ["sequence"] = 1,
            ["text"] = "Question?",
            ["final"] = false,
        };
        var response = await PostSegments(client, token, id, Batch(changed));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Keep a segment's turn, direction and order.", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Duplicate_segment_id_within_batch_with_different_order_is_400()
    {
        var (client, token, id) = await ActiveVoiceAsync(new FakeAiProvider());
        var segment = Seg("output", 1, 1, "Question?", final: false);
        var changed = new Dictionary<string, object?>
        {
            ["segmentId"] = segment["segmentId"],
            ["turnIndex"] = 1,
            ["direction"] = "output",
            ["sequence"] = 2,
            ["text"] = "Question?",
            ["final"] = false,
        };

        var response = await PostSegments(client, token, id, Batch(segment, changed));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Keep a segment's turn, direction and order.", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Answer_before_question_attaches_on_turn_creation()
    {
        var (client, token, id) = await ActiveVoiceAsync(new FakeAiProvider());
        await PostSegments(client, token, id, Batch(Seg("input", 1, 1, "Early answer.", final: true)));

        await using (var db = Factory.CreateDbContext())
        {
            Assert.False(await db.InterviewTurns.AnyAsync(t => t.InterviewId == id, Ct));
        }

        await PostSegments(client, token, id, Batch(Seg("output", 1, 1, "Late question?", final: true)));

        await using var check = Factory.CreateDbContext();
        var turn = await check.InterviewTurns.AsNoTracking().SingleAsync(t => t.InterviewId == id, Ct);
        Assert.Equal("Late question?", turn.Question);
        Assert.Equal("Early answer.", turn.Answer);
    }

    [Fact]
    public async Task Out_of_order_turns_materialize_in_order()
    {
        var (client, token, id) = await ActiveVoiceAsync(new FakeAiProvider());
        await PostSegments(client, token, id, Batch(Seg("output", 3, 1, "Third?", final: true)));
        await PostSegments(client, token, id, Batch(Seg("output", 2, 1, "Second?", final: true)));

        await using (var db = Factory.CreateDbContext())
        {
            Assert.False(await db.InterviewTurns.AnyAsync(t => t.InterviewId == id, Ct));
        }

        await PostSegments(client, token, id, Batch(Seg("output", 1, 1, "First?", final: true)));

        await using var check = Factory.CreateDbContext();
        var questions = await check.InterviewTurns.AsNoTracking()
            .Where(t => t.InterviewId == id).OrderBy(t => t.Sequence)
            .Select(t => t.Question).ToListAsync(Ct);
        Assert.Equal(["First?", "Second?", "Third?"], questions);
    }

    [Fact]
    public async Task Segments_join_by_sequence_not_arrival_order()
    {
        var (client, token, id) = await ActiveVoiceAsync(new FakeAiProvider());
        var batch = Batch(
            Seg("output", 1, 2, "second part", final: true),
            Seg("output", 1, 1, "first part", final: true));

        await PostSegments(client, token, id, batch);

        await using var db = Factory.CreateDbContext();
        var turn = await db.InterviewTurns.AsNoTracking().SingleAsync(t => t.InterviewId == id, Ct);
        Assert.Equal("first part second part", turn.Question);
    }

    [Fact]
    public async Task Segments_with_boundary_spaces_join_without_doubling()
    {
        var (client, token, id) = await ActiveVoiceAsync(new FakeAiProvider());
        var batch = Batch(
            Seg("output", 1, 1, "alpha ", final: true),
            Seg("output", 1, 2, " beta", final: true),
            Seg("output", 1, 3, "gamma", final: true));

        await PostSegments(client, token, id, batch);

        await using var db = Factory.CreateDbContext();
        var turn = await db.InterviewTurns.AsNoTracking().SingleAsync(t => t.InterviewId == id, Ct);
        Assert.Equal("alpha beta gamma", turn.Question);
    }

    [Fact]
    public async Task Text_channel_and_non_active_are_409()
    {
        var textId = await CreateAsync("text", start: true);
        using (var host = Factory.WithConfig())
        {
            var (client, token) = await ApiClient.SignedInAsync(host);
            var response = await PostSegments(client, token, textId, Batch(Seg("output", 1, 1, "Q?", final: true)));
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Contains("This interview isn't a voice interview.", await response.Content.ReadAsStringAsync(Ct));
            var abandon = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{textId}/abandon", token, null);
            Assert.Equal(HttpStatusCode.OK, abandon.StatusCode);
        }

        var readyId = await CreateAsync("voice", start: false);
        using var voiceHost = Factory.WithConfig();
        var (voiceClient, voiceToken) = await ApiClient.SignedInAsync(voiceHost);
        var notActive = await PostSegments(voiceClient, voiceToken, readyId, Batch(Seg("output", 1, 1, "Q?", final: true)));
        Assert.Equal(HttpStatusCode.Conflict, notActive.StatusCode);
        Assert.Contains("This interview isn't active.", await notActive.Content.ReadAsStringAsync(Ct));
    }

    [Theory]
    [InlineData("empty", "Send between 1 and 50 transcript segments.")]
    [InlineData("missing-id", "Provide a segment id.")]
    [InlineData("bad-id", "Provide a segment id.")]
    [InlineData("turn-zero", "Use a turn number between 1 and 1,000.")]
    [InlineData("seq-zero", "Use a segment order between 1 and 1,000.")]
    [InlineData("bad-direction", "Choose input or output.")]
    [InlineData("empty-text", "Use between 1 and 4,000 characters.")]
    public async Task Validation_messages_are_exact(string kind, string message)
    {
        var (client, token, id) = await ActiveVoiceAsync(new FakeAiProvider());
        object[] segments = kind switch
        {
            "empty" => [],
            "missing-id" => [new Dictionary<string, object?>
            {
                ["turnIndex"] = 1,
                ["direction"] = "output",
                ["sequence"] = 1,
                ["text"] = "Q?",
                ["final"] = true,
            }],
            "bad-id" => [Seg("output", 1, 1, "Q?", final: true, segmentId: "not-a-guid")],
            "turn-zero" => [Seg("output", 0, 1, "Q?", final: true)],
            "seq-zero" => [Seg("output", 1, 0, "Q?", final: true)],
            "bad-direction" => [Seg("sideways", 1, 1, "Q?", final: true)],
            "empty-text" => [Seg("output", 1, 1, "  ", final: true)],
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        var response = await ApiClient.SendAsync(
            client, HttpMethod.Post, $"/api/v1/interviews/{id}/transcript-segments", token,
            new { segments });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(message, await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Overlong_text_and_oversized_batch_are_400()
    {
        var (client, token, id) = await ActiveVoiceAsync(new FakeAiProvider());

        var longText = await PostSegments(client, token, id, Batch(Seg("output", 1, 1, new string('x', 4001), final: true)));
        Assert.Equal(HttpStatusCode.BadRequest, longText.StatusCode);
        Assert.Contains("Use between 1 and 4,000 characters.", await longText.Content.ReadAsStringAsync(Ct));

        var many = Enumerable.Range(1, 51).Select(i => Seg("output", 1, i, "Q?", final: false)).ToArray();
        var oversized = await PostSegments(client, token, id, Batch(many));
        Assert.Equal(HttpStatusCode.BadRequest, oversized.StatusCode);
        Assert.Contains("Send between 1 and 50 transcript segments.", await oversized.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Checkpoint_advances_and_summary_records_progress()
    {
        var (client, token, id) = await ActiveVoiceAsync(new FakeAiProvider());
        DateTimeOffset before;
        await using (var db = Factory.CreateDbContext())
        {
            before = (await db.Interviews.AsNoTracking().SingleAsync(r => r.Id == id, Ct)).LastCheckpointAt;
        }

        await Task.Delay(50, Ct);
        await PostSegments(client, token, id, Batch(Seg("output", 1, 1, "A distinctive question?", final: true)));

        await using var check = Factory.CreateDbContext();
        var row = await check.Interviews.AsNoTracking().SingleAsync(r => r.Id == id, Ct);
        Assert.True(row.LastCheckpointAt > before);
        Assert.Contains("A distinctive question?", row.VoiceSummary);
        var turn = await check.InterviewTurns.AsNoTracking().SingleAsync(t => t.InterviewId == id, Ct);
        var plan = JsonDocument.Parse(row.Plan);
        var display = plan.RootElement.GetProperty("competencies")
            .EnumerateArray().Single(c => c.GetProperty("key").GetString() == turn.CompetencyKey)
            .GetProperty("displayName").GetString();
        Assert.Contains(display!, row.VoiceSummary);
    }

    [Fact]
    public async Task Evaluation_row_is_written_for_an_attached_answer()
    {
        var ai = EvalAi();
        var (client, token, id) = await ActiveVoiceAsync(ai);
        await PostSegments(client, token, id, Batch(Seg("output", 1, 1, "Question?", final: true)));

        await PostSegments(client, token, id, Batch(Seg("input", 1, 1, "Answer.", final: true)));

        await WaitForEvaluationsAsync(id);
        await using var db = Factory.CreateDbContext();
        Assert.True(await db.AnswerEvaluations.AnyAsync(e => e.InterviewId == id, Ct));
    }

    [Fact]
    public async Task Attached_answer_response_does_not_wait_for_evaluation()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ai = EvalAi();
        ai.BeforeOperation = async operation =>
        {
            if (operation == FakeAiProvider.Operations.Eval)
            {
                started.TrySetResult();
                await release.Task;
            }
        };
        var (client, token, id) = await ActiveVoiceAsync(ai);
        await PostSegments(client, token, id, Batch(Seg("output", 1, 1, "Question?", final: true)));

        try
        {
            var response = await PostSegments(client, token, id, Batch(Seg("input", 1, 1, "Answer.", final: true)))
                .WaitAsync(TimeSpan.FromSeconds(5), Ct);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            await started.Task.WaitAsync(TimeSpan.FromSeconds(5), Ct);
            await using var db = Factory.CreateDbContext();
            Assert.False(await db.AnswerEvaluations.AnyAsync(e => e.InterviewId == id, Ct));
        }
        finally
        {
            release.TrySetResult();
        }

        await WaitForEvaluationsAsync(id);
    }

    [Fact]
    public async Task Voice_context_names_next_competency_without_directive_note()
    {
        var ai = EvalAi(directive: new EvaluationDirectiveModel(EvaluationDirectiveTypes.Topic, null, PrivateNote));
        var (client, token, id) = await ActiveVoiceAsync(ai);
        await PostSegments(client, token, id, Batch(Seg("output", 1, 1, "Question?", final: true)));

        var response = await PostSegments(client, token, id, Batch(Seg("input", 1, 1, "Answer.", final: true)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        var voiceContext = body.GetProperty("voiceContext").GetString();
        Assert.False(string.IsNullOrWhiteSpace(voiceContext));
        Assert.DoesNotContain(PrivateNote, voiceContext);
        var expected = await NextCompetencyDisplayAsync(id);
        Assert.Contains(expected, voiceContext);
    }

    [Fact]
    public async Task Steering_uses_lagged_directive_never_the_fresh_one()
    {
        // Competency keys come from the created interview's plan.
        var probe = await ActiveVoiceAsync(new FakeAiProvider());
        var keys = await PlanCompetencyKeysAsync(probe.Id);
        Assert.True(keys.Count >= 3);
        var probeAbandon = await ApiClient.SendAsync(
            probe.Client, HttpMethod.Post, $"/api/v1/interviews/{probe.Id}/abandon", probe.Token, null);
        Assert.Equal(HttpStatusCode.OK, probeAbandon.StatusCode);
        var laggedKey = keys[1];
        var freshKey = keys[2];

        var calls = 0;
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ =>
        {
            calls++;
            var target = calls == 1 ? laggedKey : freshKey;
            return EvalModel(new EvaluationDirectiveModel(EvaluationDirectiveTypes.Topic, target, PrivateNote));
        };
        var (client, token, id) = await ActiveVoiceAsync(ai);
        Assert.NotEqual(probe.Id, id);

        await PostSegments(client, token, id, Batch(Seg("output", 1, 1, "Q1?", final: true)));
        await PostSegments(client, token, id, Batch(Seg("input", 1, 1, "A1.", final: true)));
        await WaitForEvaluationsAsync(id);
        await PostSegments(client, token, id, Batch(Seg("output", 2, 1, "Q2?", final: true)));
        var response = await PostSegments(client, token, id, Batch(Seg("input", 2, 1, "A2.", final: true)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var voiceContext = (await ApiClient.ReadJson(response)).GetProperty("voiceContext").GetString()!;
        var laggedDisplay = await DisplayNameAsync(id, laggedKey);
        var freshDisplay = await DisplayNameAsync(id, freshKey);
        Assert.Contains(laggedDisplay, voiceContext);
        Assert.DoesNotContain(freshDisplay, voiceContext);
        Assert.DoesNotContain(PrivateNote, voiceContext);
    }

    [Fact]
    public async Task Over_reservation_pauses_and_suppresses_voice_context()
    {
        var (client, token, id) = await ActiveVoiceAsync(EvalAi());
        await PostSegments(client, token, id, Batch(Seg("output", 1, 1, "Question?", final: true)));

        await using (var db = Factory.CreateDbContext())
        {
            await InsertLedgerRowAsync(db, Guid.NewGuid(), $"interview:{id}:turn:seeded", 9999m, DateTimeOffset.UtcNow);
        }

        var response = await PostSegments(client, token, id, Batch(Seg("input", 1, 1, "Answer.", final: true)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ApiClient.ReadJson(response);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("voiceContext").ValueKind);
        Assert.Equal("paused", body.GetProperty("envelope").GetProperty("interview").GetProperty("status").GetString());
        Assert.Equal("budget", body.GetProperty("envelope").GetProperty("interview").GetProperty("pausedReason").GetString());
    }

    [Fact]
    public async Task Closing_output_is_not_materialized_as_an_unanswered_turn()
    {
        var (client, token, id) = await ActiveVoiceAsync(new FakeAiProvider());
        await PostSegments(client, token, id, Batch(Seg("output", 1, 1, "Question?", final: true)));
        await PostSegments(client, token, id, Batch(Seg("input", 1, 1, "Answer.", final: true)));

        var response = await PostSegments(client, token, id, Batch(Seg(
            "output",
            2,
            1,
            "We've covered all our topics for today. Our interview is complete. Thank you for your time.",
            final: true)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = Factory.CreateDbContext();
        var turn = await db.InterviewTurns.AsNoTracking().SingleAsync(t => t.InterviewId == id, Ct);
        Assert.Equal(1, turn.Sequence);
        Assert.DoesNotContain("interview is complete", turn.Question, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Segment_id_reused_on_another_interview_inserts_a_new_row()
    {
        var (client, token, id) = await ActiveVoiceAsync(new FakeAiProvider());
        var segment = Seg("output", 1, 1, "Question?", final: true);
        await PostSegments(client, token, id, Batch(segment));

        var abandon = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/abandon", token, null);
        Assert.Equal(HttpStatusCode.OK, abandon.StatusCode);

        var secondId = await CreateAsync("voice", start: true);
        var response = await PostSegments(client, token, secondId, Batch(segment));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = Factory.CreateDbContext();
        Assert.Equal(2, await db.TranscriptSegments.CountAsync(
            s => s.SegmentId == Guid.Parse(segment["segmentId"]!.ToString()!), Ct));
    }

    [Fact]
    public async Task A_spoken_theme_question_makes_a_behavioral_turn()
    {
        var (client, token, id) = await ActiveVoiceAsync(new FakeAiProvider(), "mid");
        var theme = await PlanThemeAsync(id);

        await PostSegments(client, token, id, Batch(Seg("output", 1, 1, $"Thanks. {theme.VoiceQuestion}", final: true)));
        await PostSegments(client, token, id, Batch(Seg("output", 2, 1, "How would you cache it?", final: true)));

        await using var db = Factory.CreateDbContext();
        var turns = await db.InterviewTurns.AsNoTracking()
            .Where(t => t.InterviewId == id).OrderBy(t => t.Sequence).ToListAsync(Ct);
        Assert.Equal(theme.Key, turns[0].CompetencyKey);
        Assert.Equal("behavioral", turns[0].QuestionType);
        Assert.False(BehavioralThemes.IsBehavioralKey(turns[1].CompetencyKey));
        Assert.Equal("live_voice", turns[1].QuestionType);
    }

    [Fact]
    public async Task A_themed_interview_holds_notes_for_the_theme_and_then_asks_for_the_closing_question()
    {
        var (client, token, id) = await ActiveVoiceAsync(EvalAi(), "mid");
        var theme = await PlanThemeAsync(id);

        async Task<string?> ExchangeAsync(int turnIndex, string question)
        {
            await PostSegments(client, token, id, Batch(Seg("output", turnIndex, 1, question, final: true)));
            var response = await PostSegments(client, token, id, Batch(Seg("input", turnIndex, 1, "Answer.", final: true)));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await ApiClient.ReadJson(response)).GetProperty("voiceContext").GetString();
        }

        Assert.Null(await ExchangeAsync(1, "How would you cache it?"));
        Assert.Contains("Next topic:", await ExchangeAsync(2, theme.VoiceQuestion));

        await using (var db = Factory.CreateDbContext())
        {
            await db.Database.ExecuteSqlAsync($"UPDATE interviews SET active_seconds = 1680 WHERE id = {id}", Ct);
        }

        var wrapUp = await ExchangeAsync(3, "How would you test it?");
        Assert.Contains("Ask no theme", wrapUp);
        Assert.Contains(BehavioralThemes.ClosingQuestion, wrapUp);
        Assert.DoesNotContain("Ask no theme", await ExchangeAsync(4, BehavioralThemes.ClosingQuestion));

        await WaitForEvaluationsAsync(id);
    }

    private async Task<BehavioralTheme> PlanThemeAsync(Guid interviewId)
    {
        await using var db = Factory.CreateDbContext();
        var plan = await db.Interviews.AsNoTracking()
            .Where(row => row.Id == interviewId).Select(row => row.Plan).SingleAsync(Ct);
        return BehavioralThemes.Find(Assert.Single(new InterviewPlanner().Parse(plan).BehavioralThemes))!;
    }

    private async Task WaitForEvaluationsAsync(Guid interviewId)
    {
        for (var attempt = 0; attempt < 100; attempt += 1)
        {
            await using var db = Factory.CreateDbContext();
            if (await db.AnswerEvaluations.AnyAsync(e => e.InterviewId == interviewId, Ct))
            {
                return;
            }

            await Task.Delay(25, Ct);
        }

        Assert.Fail("Background evaluation did not finish in time.");
    }

    private async Task<string> NextCompetencyDisplayAsync(Guid interviewId)
    {
        await using var db = Factory.CreateDbContext();
        var row = await db.Interviews.AsNoTracking().SingleAsync(r => r.Id == interviewId, Ct);
        var plan = JsonDocument.Parse(row.Plan);
        return plan.RootElement.GetProperty("competencies")
            .EnumerateArray()
            .Single(c => c.GetProperty("key").GetString() == row.VoiceNextCompetency)
            .GetProperty("displayName").GetString()!;
    }

    private async Task<List<string>> PlanCompetencyKeysAsync(Guid interviewId)
    {
        await using var db = Factory.CreateDbContext();
        var planJson = await db.Interviews.AsNoTracking().Where(r => r.Id == interviewId).Select(r => r.Plan).SingleAsync(Ct);
        return JsonDocument.Parse(planJson).RootElement.GetProperty("competencies")
            .EnumerateArray().Select(c => c.GetProperty("key").GetString()!).ToList();
    }

    private async Task<string> DisplayNameAsync(Guid interviewId, string key)
    {
        await using var db = Factory.CreateDbContext();
        var planJson = await db.Interviews.AsNoTracking().Where(r => r.Id == interviewId).Select(r => r.Plan).SingleAsync(Ct);
        return JsonDocument.Parse(planJson).RootElement.GetProperty("competencies")
            .EnumerateArray().Single(c => c.GetProperty("key").GetString() == key)
            .GetProperty("displayName").GetString()!;
    }

    private static FakeAiProvider EvalAi(EvaluationDirectiveModel? directive = null)
    {
        var ai = new FakeAiProvider();
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel(directive);
        return ai;
    }

    private static EvaluationModel EvalModel(EvaluationDirectiveModel? directive = null) => new(
        [new EvaluationDimensionModel("technical_accuracy", "Model Name", 8m, true, "A measurable claim.")],
        ["a strength"],
        ["a weakness"],
        "a better answer",
        directive ?? new EvaluationDirectiveModel(EvaluationDirectiveTypes.None, null, null));

    // Junior plans have no behavioral round.
    private async Task<(HttpClient Client, string Token, Guid Id)> ActiveVoiceAsync(
        FakeAiProvider ai,
        string targetLevel = "junior")
    {
        await SetVoiceConsentAsync(DateTimeOffset.UtcNow, "2026-12-19-user-keys", null);
        // Not disposed: the returned client must outlive this helper for the rest of the test.
        var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/interviews", token, new
        {
            careerProfileKey = ProfileKey,
            targetLevel,
            mode = "interview",
            channel = "voice",
            durationLimitMinutes = 30,
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await ApiClient.ReadJson(created)).GetProperty("interview").GetProperty("id").GetGuid();
        var started = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/start", token, null);
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        // The host must outlive the requests in the test; the client holds its handlers.
        return (client, token, id);
    }

    private async Task<Guid> CreateAsync(string channel, bool start)
    {
        await SetVoiceConsentAsync(DateTimeOffset.UtcNow, "2026-12-19-user-keys", null);
        var ai = new FakeAiProvider
        {
            Respond = _ => new InterviewCoach.Infrastructure.Interviews.TurnModel("Opening question?", false, "concept"),
        };
        ai.RespondByOperation[FakeAiProvider.Operations.Eval] = _ => EvalModel();
        var host = Factory.WithDocumentFakes(ai, new InMemoryDocumentStorage());
        var (client, token) = await ApiClient.SignedInAsync(host);
        var created = await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/interviews", token, new
        {
            careerProfileKey = ProfileKey,
            targetLevel = "mid",
            mode = "interview",
            channel,
            durationLimitMinutes = 30,
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await ApiClient.ReadJson(created)).GetProperty("interview").GetProperty("id").GetGuid();
        if (start)
        {
            var started = await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/start", token, null);
            Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        }

        return id;
    }

    private async Task SetVoiceConsentAsync(DateTimeOffset? at, string? version, DateTimeOffset? withdrawn)
    {
        await using var db = Factory.CreateDbContext();
        var settings = await db.AppSettings.SingleAsync(Ct);
        settings.VoiceConsentAt = at;
        settings.VoiceConsentVersion = version;
        settings.VoiceConsentWithdrawnAt = withdrawn;
        await db.SaveChangesAsync(Ct);
    }

    private static async Task<HttpResponseMessage> PostSegments(HttpClient client, string token, Guid id, object body) =>
        await ApiClient.SendAsync(client, HttpMethod.Post, $"/api/v1/interviews/{id}/transcript-segments", token, body);

    private static object Batch(params object[] segments) => new Dictionary<string, object?> { ["segments"] = segments };

    private static Dictionary<string, object?> Seg(
        string direction, int turnIndex, int sequence, string text, bool final, object? segmentId = null) => new()
    {
        ["segmentId"] = segmentId ?? Guid.NewGuid().ToString(),
        ["turnIndex"] = turnIndex,
        ["direction"] = direction,
        ["sequence"] = sequence,
        ["text"] = text,
        ["final"] = final,
    };
}

