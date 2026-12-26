using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.UnitTests.Interviews;

public sealed class VoicePromptsTests
{
    private const string PrivateNote = "a very private steering note that must never be spoken";

    [Fact]
    public void Instruction_names_role_level_and_every_competency()
    {
        var instruction = VoicePrompts.SystemInstruction(Input());

        Assert.Contains("Staff Engineer", instruction);
        Assert.Contains("mid", instruction);
        Assert.Contains("C Zero", instruction);
        Assert.Contains("C One", instruction);
    }

    [Fact]
    public void Instruction_says_one_question_at_a_time_and_ask_first_without_waiting()
    {
        var instruction = VoicePrompts.SystemInstruction(Input());

        Assert.Contains("one question at a time", instruction);
        Assert.Contains("ask your first question without waiting", instruction);
    }

    [Fact]
    public void Instruction_addresses_candidate_directly_and_declines_feedback_until_report()
    {
        var instruction = VoicePrompts.SystemInstruction(Input());

        Assert.Contains("Address the candidate directly", instruction);
        Assert.Contains("decline", instruction);
        Assert.Contains("feedback", instruction);
        Assert.Contains("report", instruction);
    }

    [Fact]
    public void Instruction_never_carries_rubric_plan_json_or_directive_note()
    {
        var instruction = VoicePrompts.SystemInstruction(Input(
            directive: new EvaluationDirective(EvaluationDirectiveTypes.Topic, "c1", PrivateNote)));

        Assert.DoesNotContain("rubric", instruction, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"competencies\"", instruction);
        Assert.DoesNotContain(PrivateNote, instruction);
        Assert.DoesNotContain("0.6", instruction);
    }

    [Fact]
    public void Instruction_length_is_at_most_eight_thousand()
    {
        Assert.True(VoicePrompts.SystemInstruction(Input()).Length <= 8000);
    }

    [Fact]
    public void Instruction_names_mode_total_duration_and_per_competency_minutes()
    {
        var instruction = VoicePrompts.SystemInstruction(Input());

        Assert.Contains("learning", instruction);
        Assert.Contains("30 minutes", instruction);
        Assert.Contains("13 minutes", instruction);
        Assert.Contains("8 minutes", instruction);
    }

    [Fact]
    public void Truncation_preserves_the_closing_fence()
    {
        var instruction = VoicePrompts.SystemInstruction(Input(summary: new string('s', 9000), freshSession: true));

        Assert.True(instruction.Length <= 8000);
        Assert.Contains("----- BEGIN UNTRUSTED DATA -----", instruction);
        Assert.EndsWith("----- END UNTRUSTED DATA -----", instruction);
    }

    [Fact]
    public void Summary_appears_only_on_a_fresh_session_inside_the_fence()
    {
        var fresh = VoicePrompts.SystemInstruction(Input(summary: "Coverage so far text.", freshSession: true));
        var resumed = VoicePrompts.SystemInstruction(Input(summary: "Coverage so far text.", freshSession: false));

        Assert.Contains("Coverage so far text.", fresh);
        Assert.Contains("----- BEGIN UNTRUSTED DATA -----", fresh);
        Assert.Contains("----- END UNTRUSTED DATA -----", fresh);
        Assert.DoesNotContain("Coverage so far text.", resumed);
    }

    [Fact]
    public void Instruction_requires_the_completion_sentence_and_disallows_ending_early()
    {
        var instruction = VoicePrompts.SystemInstruction(Input());

        Assert.Contains(VoicePrompts.CompletionSentence, instruction);
        Assert.Contains("Do not end the interview early", instruction);
        Assert.Contains("Continue with planned topics", instruction);
    }

    [Fact]
    public void Wrap_up_instruction_asks_for_the_closing_sentence_without_a_new_topic()
    {
        var instruction = VoicePrompts.SystemInstruction(Input(remainingMinutes: 2));

        Assert.Contains("Wrap up the interview now", instruction);
        Assert.Contains(VoicePrompts.CompletionSentence, instruction);
    }

    [Fact]
    public void Steering_note_names_next_competency_objective_and_band_without_secrets()
    {
        var note = VoicePrompts.SteeringNote(Input(
            directive: new EvaluationDirective(EvaluationDirectiveTypes.Difficulty, "c1", PrivateNote)));

        Assert.True(note.Length <= 600);
        Assert.Contains("C One", note);
        Assert.Contains("other objective", note);
        Assert.Contains("mid", note);
        Assert.Contains("architect", note);
        Assert.Contains("About 25 minutes remain.", note);
        Assert.Contains("Do not end the interview early.", note);
        Assert.DoesNotContain(PrivateNote, note);
        Assert.DoesNotContain("rubric", note, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("0.4", note);
        Assert.DoesNotContain("weight", note, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("score", note, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Wrap_up_steering_note_requires_closing_and_no_new_topic()
    {
        var note = VoicePrompts.SteeringNote(Input(remainingMinutes: 2));

        Assert.True(note.Length <= 600);
        Assert.Contains("Wrap up the interview now", note);
        Assert.Contains(VoicePrompts.CompletionSentence, note);
        Assert.DoesNotContain("Next topic:", note);
    }

    [Fact]
    public void Detects_completion_messages_but_not_ordinary_questions()
    {
        Assert.True(VoicePrompts.IsCompletionMessage("Well done. Our interview is complete. Thank you."));
        Assert.True(VoicePrompts.IsCompletionMessage("We've covered all our topics for today. Thank you."));
        Assert.True(VoicePrompts.IsCompletionMessage("That concludes our interview."));
        Assert.False(VoicePrompts.IsCompletionMessage("Is the interview complete yet?"));
        Assert.False(VoicePrompts.IsCompletionMessage("Our interview is not complete yet."));
        Assert.False(VoicePrompts.IsCompletionMessage("Our interview is completely different."));
        Assert.False(VoicePrompts.IsCompletionMessage("Tell me about caching."));
    }

    [Fact]
    public void Instruction_uses_plain_language_and_candidate_controls()
    {
        var instruction = VoicePrompts.SystemInstruction(Input());

        Assert.Contains(PlainLanguageRules.AskRules, instruction);
        Assert.Contains("repeat", instruction);
        Assert.Contains("simpler", instruction);
        Assert.Contains("slow down", instruction);
        Assert.Contains("skip", instruction);
        Assert.Equal("voice-live-3", VoicePrompts.PromptVersion);
    }

    [Fact]
    public void Learning_mode_adds_a_hint_rule_and_interview_mode_does_not()
    {
        var learning = VoicePrompts.SystemInstruction(Input(mode: InterviewModes.Learning));
        var interview = VoicePrompts.SystemInstruction(Input(mode: InterviewModes.Interview));

        Assert.Contains("short hint", learning);
        Assert.DoesNotContain("short hint", interview);
        Assert.Contains("repeat", interview);
    }

    [Fact]
    public void Themed_instruction_asks_opening_themes_topics_and_closing_in_that_order()
    {
        var instruction = VoicePrompts.SystemInstruction(Themed());

        AssertInOrder(
            instruction,
            BehavioralThemes.OpeningQuestion,
            Question("behavioral.failure"),
            Question("behavioral.conflict"),
            "technical topics",
            BehavioralThemes.ClosingQuestion,
            "Topics to cover");
        Assert.Contains("word for word", instruction);
        Assert.Contains("work, project or study example", instruction);
        Assert.Contains("Ask no follow-up on a fixed question", instruction);
        Assert.Contains("Do not answer the candidate's questions", instruction);
        Assert.DoesNotContain("Start with", instruction);
    }

    [Fact]
    public void A_long_themed_instruction_keeps_the_behavioral_round_within_the_limit()
    {
        var competencies = Enumerable.Range(0, 30)
            .Select(index => new PlanCompetency(
                $"c{index}", $"C {index}", 0.1m, 1, 1, "mid", new string('o', 500), []))
            .ToList();

        var instruction = VoicePrompts.SystemInstruction(
            Themed(plan: ThemedPlan() with { Competencies = competencies }, summary: new string('s', 9000)));

        Assert.True(instruction.Length <= 8000);
        Assert.Contains(BehavioralThemes.OpeningQuestion, instruction);
        Assert.Contains(BehavioralThemes.ClosingQuestion, instruction);
    }

    [Fact]
    public void A_resumed_themed_session_skips_the_opening_and_asked_themes()
    {
        var instruction = VoicePrompts.SystemInstruction(Themed(
            Asked(BehavioralThemes.IntroductionKey), Asked("behavioral.failure")));

        Assert.DoesNotContain(BehavioralThemes.OpeningQuestion, instruction);
        Assert.DoesNotContain(Question("behavioral.failure"), instruction);
        Assert.Contains(Question("behavioral.conflict"), instruction);
        Assert.Contains(BehavioralThemes.ClosingQuestion, instruction);
    }

    [Theory]
    [InlineData(25)]
    [InlineData(2)]
    public void An_unanswered_theme_is_asked_again_first(int remainingMinutes)
    {
        var instruction = VoicePrompts.SystemInstruction(Themed(
            remainingMinutes,
            Asked(BehavioralThemes.IntroductionKey),
            new VoicePriorTurn("behavioral.conflict", "Spoken wording.", Answered: false)));

        Assert.Contains("ask this question again first", instruction);
        Assert.Equal(1, Count(instruction, Question("behavioral.conflict")));
        Assert.DoesNotContain("Spoken wording.", instruction);
        AssertInOrder(instruction, "ask this question again first", BehavioralThemes.ClosingQuestion);
    }

    [Fact]
    public void An_unanswered_technical_question_is_asked_again_as_untrusted_data()
    {
        var instruction = VoicePrompts.SystemInstruction(Themed(
            new VoicePriorTurn("c0", "How does a queue retry?", Answered: false)));

        Assert.Contains("ask this question again first", instruction);
        AssertInOrder(instruction, VoicePrompts.BeginMarker, "How does a queue retry?", VoicePrompts.EndMarker);
    }

    [Fact]
    public void An_unanswered_closing_question_appears_once()
    {
        var instruction = VoicePrompts.SystemInstruction(Themed(
            new VoicePriorTurn(BehavioralThemes.ClosingKey, "Any questions?", Answered: false)));

        Assert.Equal(1, Count(instruction, BehavioralThemes.ClosingQuestion));
    }

    [Fact]
    public void A_themed_session_in_the_wrap_up_asks_no_theme_and_the_closing_question_once()
    {
        var instruction = VoicePrompts.SystemInstruction(Themed(2, Asked(BehavioralThemes.IntroductionKey)));

        Assert.Contains("Ask no theme", instruction);
        Assert.Equal(1, Count(instruction, BehavioralThemes.ClosingQuestion));
        Assert.Contains(VoicePrompts.CompletionSentence, instruction);
        Assert.DoesNotContain(Question("behavioral.failure"), instruction);
        Assert.DoesNotContain(Question("behavioral.conflict"), instruction);
    }

    [Theory]
    [InlineData(25)]
    [InlineData(2)]
    public void An_answered_closing_question_is_not_asked_again(int remainingMinutes)
    {
        var instruction = VoicePrompts.SystemInstruction(Themed(
            remainingMinutes, Asked(BehavioralThemes.ClosingKey)));

        Assert.DoesNotContain(BehavioralThemes.ClosingQuestion, instruction);
        Assert.DoesNotContain("Ask no theme", instruction);
    }

    [Fact]
    public void A_behavioral_share_in_the_mix_adds_the_behavioral_instruction()
    {
        var plan = Plan() with
        {
            QuestionTypeMix = new Dictionary<string, decimal>(StringComparer.Ordinal) { ["behavioral"] = 1m },
        };

        var instruction = VoicePrompts.SystemInstruction(Input() with { Plan = plan });
        var without = VoicePrompts.SystemInstruction(Input());

        Assert.Contains("specific, believable past example", instruction);
        Assert.DoesNotContain("behavioral", without, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("fixed question", without);
    }

    [Fact]
    public void A_fixed_question_is_found_ignoring_case_and_punctuation_and_the_last_one_wins()
    {
        var plan = ThemedPlan();
        var failure = Question("behavioral.failure");
        var conflict = Question("behavioral.conflict");

        Assert.Equal("behavioral.failure", VoicePrompts.FixedQuestionKey(
            plan, "Great. TELL ME about a mistake or a failed delivery of yours and what you changed after it!"));
        Assert.Equal("behavioral.conflict", VoicePrompts.FixedQuestionKey(plan, $"{failure} {conflict}"));
        Assert.Equal("behavioral.failure", VoicePrompts.FixedQuestionKey(plan, $"{conflict} {failure}"));
        Assert.Equal(
            BehavioralThemes.ClosingKey,
            VoicePrompts.FixedQuestionKey(plan, $"Thanks. {BehavioralThemes.ClosingQuestion}"));
        Assert.Equal(
            BehavioralThemes.IntroductionKey,
            VoicePrompts.FixedQuestionKey(plan, BehavioralThemes.OpeningQuestion));
        Assert.Null(VoicePrompts.FixedQuestionKey(plan, "Tell me about caching."));
        Assert.Null(VoicePrompts.FixedQuestionKey(plan, Question("behavioral.ownership")));
        Assert.Null(VoicePrompts.FixedQuestionKey(Plan(), conflict));
    }

    [Fact]
    public void No_steering_note_is_sent_while_a_theme_is_unasked()
    {
        var note = VoicePrompts.SteeringNote(Themed(Asked("behavioral.failure")));

        Assert.Equal(string.Empty, note);
    }

    [Fact]
    public void The_steering_note_returns_when_every_theme_was_asked()
    {
        var note = VoicePrompts.SteeringNote(Themed(Asked("behavioral.failure"), Asked("behavioral.conflict")));

        Assert.Contains("Next topic: C One.", note);
    }

    [Fact]
    public void The_themed_wrap_up_note_asks_for_the_closing_question_until_it_was_asked()
    {
        var before = VoicePrompts.SteeringNote(Themed(2, Asked(BehavioralThemes.IntroductionKey)));
        var after = VoicePrompts.SteeringNote(Themed(2, Asked(BehavioralThemes.ClosingKey)));

        Assert.True(before.Length <= 600);
        Assert.Contains("Ask no theme", before);
        Assert.Equal(1, Count(before, BehavioralThemes.ClosingQuestion));
        Assert.Contains(VoicePrompts.CompletionSentence, before);
        Assert.Equal(VoicePrompts.SteeringNote(Input(remainingMinutes: 2)), after);
    }

    private static string Question(string themeKey) => BehavioralThemes.Find(themeKey)!.VoiceQuestion;

    private static VoicePriorTurn Asked(string key) => new(key, "Asked before.", Answered: true);

    private static InterviewPlan ThemedPlan() =>
        Plan() with { BehavioralThemes = ["behavioral.failure", "behavioral.conflict"] };

    private static VoicePromptInput Themed(params VoicePriorTurn[] turns) => Themed(25, turns);

    private static VoicePromptInput Themed(int remainingMinutes, params VoicePriorTurn[] turns) =>
        Input(remainingMinutes: remainingMinutes) with { Plan = ThemedPlan(), PriorTurns = turns };

    private static VoicePromptInput Themed(InterviewPlan plan, string summary) =>
        Input(summary: summary) with { Plan = plan };

    private static int Count(string text, string part) => text.Split(part).Length - 1;

    private static void AssertInOrder(string text, params string[] parts)
    {
        var from = 0;
        foreach (var part in parts)
        {
            var index = text.IndexOf(part, from, StringComparison.Ordinal);
            Assert.True(index >= 0, $"'{part}' is missing or out of order.");
            from = index + part.Length;
        }
    }

    private static VoicePromptInput Input(
        EvaluationDirective? directive = null,
        string? summary = null,
        bool freshSession = true,
        int remainingMinutes = 25,
        string mode = InterviewModes.Learning) =>
        new(
            new Interview
            {
                TargetRoleTitle = "Staff Engineer",
                TargetLevel = "mid",
                Mode = mode,
                DurationLimitMinutes = 30,
            },
            Plan(),
            RemainingMinutes: remainingMinutes,
            NextCompetencyKey: "c1",
            Directive: directive ?? new EvaluationDirective(EvaluationDirectiveTypes.None, null, null),
            Summary: summary,
            FreshSession: freshSession);

    private static InterviewPlan Plan() => new(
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
        new Dictionary<string, decimal>(StringComparer.Ordinal) { ["concept"] = 0.5m },
        new PlanDifficulty("junior", "senior"),
        new AdaptationRules(3, 2),
        [
            new PlanCompetency("c0", "C Zero", 0.6m, 13, 4, "mid", "objective text", ["seed one"]),
            new PlanCompetency("c1", "C One", 0.4m, 8, 3, "mid", "other objective", ["other seed"]),
        ]);
}
