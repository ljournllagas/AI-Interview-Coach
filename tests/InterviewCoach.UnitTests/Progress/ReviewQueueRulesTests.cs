using InterviewCoach.Application.Progress;

namespace InterviewCoach.UnitTests.Progress;

public sealed class ReviewQueueRulesTests
{
    private static readonly Guid PlanItemId = Guid.Parse("8f0c2a41-3b6d-4e5f-9a7b-1c2d3e4f5a6b");

    private static readonly Guid LessonId = Guid.Parse("1a2b3c4d-5e6f-4a7b-8c9d-0e1f2a3b4c5d");

    private static readonly DateTimeOffset Base = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Source_constants_are_lowercase_values_and_weak_interval_is_two_days()
    {
        Assert.Equal("learning_plan", ReviewQueueRules.SourceLearningPlan);
        Assert.Equal("quiz_miss", ReviewQueueRules.SourceQuizMiss);
        Assert.Equal("drill", ReviewQueueRules.SourceDrill);
        Assert.Equal("prep_bank", ReviewQueueRules.SourcePrepBank);
        Assert.Equal(5, ReviewQueueRules.MaxSessionItems);
        Assert.Equal(TimeSpan.FromDays(2), ReviewQueueRules.WeakReviewInterval);
        Assert.Equal(LearningPlanRules.ReviewInterval(2, null), ReviewQueueRules.WeakReviewInterval);
    }

    [Theory]
    [InlineData("2026-12-21T15:59:59Z", "2026-12-21")]
    [InlineData("2026-12-21T16:00:00Z", "2026-12-22")]
    public void ManilaToday_uses_utc_plus_eight_boundary(string utc, string expected)
    {
        var now = DateTimeOffset.Parse(utc, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(expected, ReviewQueueRules.ManilaToday(now));
    }

    [Fact]
    public void CanonicalizeSource_trims_and_requires_exact_lowercase()
    {
        Assert.Equal("learning_plan", ReviewQueueRules.CanonicalizeSource(" learning_plan "));
        Assert.Equal("quiz_miss", ReviewQueueRules.CanonicalizeSource("quiz_miss"));
        Assert.Equal("drill", ReviewQueueRules.CanonicalizeSource("drill"));
        Assert.Equal("prep_bank", ReviewQueueRules.CanonicalizeSource(" prep_bank "));
        Assert.Null(ReviewQueueRules.CanonicalizeSource("Prep_Bank"));
        Assert.Null(ReviewQueueRules.CanonicalizeSource("Learning_Plan"));
        Assert.Null(ReviewQueueRules.CanonicalizeSource("DRILL"));
        Assert.Null(ReviewQueueRules.CanonicalizeSource("other"));
        Assert.Null(ReviewQueueRules.CanonicalizeSource("   "));
        Assert.Null(ReviewQueueRules.CanonicalizeSource(null));
    }

    [Fact]
    public void Key_builders_emit_canonical_forms()
    {
        Assert.Equal("8f0c2a41-3b6d-4e5f-9a7b-1c2d3e4f5a6b", ReviewQueueRules.LearningPlanKey(PlanItemId));
        Assert.Equal("1a2b3c4d-5e6f-4a7b-8c9d-0e1f2a3b4c5d:q1", ReviewQueueRules.QuizMissKey(LessonId, "q1"));
        Assert.Equal("ai-engineer:ai-rag-retrieval-quality", ReviewQueueRules.DrillKey("ai-engineer", "ai-rag-retrieval-quality"));
    }

    [Fact]
    public void Learning_plan_key_accepts_uppercase_and_braced_guids_and_canonicalizes_lowercase_d()
    {
        var canonical = PlanItemId.ToString("D").ToLowerInvariant();
        foreach (var input in new[]
                 {
                     $" {PlanItemId.ToString("D").ToUpperInvariant()} ",
                     "{" + PlanItemId.ToString("D").ToUpperInvariant() + "}",
                     PlanItemId.ToString("D"),
                 })
        {
            Assert.True(ReviewQueueRules.TryCanonicalizeItemKey("learning_plan", input, out var key));
            Assert.Equal(canonical, key);
        }

        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("learning_plan", "not-a-guid", out _));
    }

    [Theory]
    [InlineData("q1")]
    [InlineData("q10")]
    [InlineData("q4")]
    public void Quiz_miss_key_accepts_valid_question_ids(string questionId)
    {
        var input = $"{LessonId.ToString("D").ToUpperInvariant()}:{questionId}";
        Assert.True(ReviewQueueRules.TryCanonicalizeItemKey("quiz_miss", input, out var key));
        Assert.Equal($"{LessonId:D}:{questionId}", key);
    }

    [Theory]
    [InlineData("q0")]
    [InlineData("Q1")]
    [InlineData("question-1")]
    [InlineData("")]
    [InlineData("q1:q2")]
    [InlineData(" q1")]
    public void Quiz_miss_key_rejects_invalid_question_ids(string questionId)
    {
        var input = $"{LessonId:D}:{questionId}";
        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("quiz_miss", input, out _));
    }

    [Fact]
    public void Quiz_miss_key_rejects_missing_colon_and_invalid_or_missing_lesson_guid()
    {
        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("quiz_miss", "q1", out _));
        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("quiz_miss", $":q1", out _));
        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("quiz_miss", $"not-a-guid:q1", out _));
    }

    [Fact]
    public void Drill_key_trims_whole_key_then_requires_two_non_whitespace_segments()
    {
        Assert.True(ReviewQueueRules.TryCanonicalizeItemKey("drill", " ai-engineer:ai-rag ", out var key));
        Assert.Equal("ai-engineer:ai-rag", key);

        Assert.True(ReviewQueueRules.TryCanonicalizeItemKey("drill", "AI-Engineer:Drill", out var cased));
        Assert.Equal("AI-Engineer:Drill", cased);

        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("drill", "ai engineer:drill", out _));
        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("drill", "ai-engineer:drill id", out _));
        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("drill", "ai-engineer", out _));
        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("drill", "ai:engineer:drill", out _));
        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("drill", "ai-engineer:", out _));
        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("drill", ":drill", out _));
    }

    [Fact]
    public void Union_key_syntax_accepts_guid_or_two_non_whitespace_segments()
    {
        Assert.True(ReviewQueueRules.IsValidItemKeySyntax(PlanItemId.ToString("D").ToUpperInvariant()));
        Assert.True(ReviewQueueRules.IsValidItemKeySyntax("{8F0C2A41-3B6D-4E5F-9A7B-1C2D3E4F5A6B}"));
        Assert.True(ReviewQueueRules.IsValidItemKeySyntax("a:b"));
        Assert.True(ReviewQueueRules.IsValidItemKeySyntax(" ai-engineer:drill "));

        Assert.True(ReviewQueueRules.IsValidItemKeySyntax("ai-engineer:drill"));
        Assert.True(ReviewQueueRules.IsValidItemKeySyntax("async-await"));
        Assert.True(ReviewQueueRules.IsValidItemKeySyntax("a"));

        foreach (var malformed in new[] { "???", "a:b:c", "a:", ":b", "a b:c", "a:b c", "   ", "" })
        {
            Assert.False(ReviewQueueRules.IsValidItemKeySyntax(malformed), malformed);
        }
    }

    [Fact]
    public void SelectSession_round_robins_in_fixed_source_order_and_caps_at_five()
    {
        var selected = ReviewQueueRules.SelectSession(
            ["lp1", "lp2", "lp3"],
            ["qm1", "qm2", "qm3"],
            ["dr1", "dr2", "dr3"],
            []);
        Assert.Equal(["lp1", "qm1", "dr1", "lp2", "qm2"], selected);
    }

    [Fact]
    public void SelectSession_round_robins_four_sources_and_keeps_order_when_prep_bank_is_empty()
    {
        var fourSources = ReviewQueueRules.SelectSession(
            ["lp1", "lp2"],
            ["qm1", "qm2"],
            ["dr1", "dr2"],
            ["pb1", "pb2"]);
        Assert.Equal(["lp1", "qm1", "dr1", "pb1", "lp2"], fourSources);

        var withoutPrepBank = ReviewQueueRules.SelectSession(
            ["lp1", "lp2"],
            ["qm1", "qm2"],
            ["dr1", "dr2"],
            []);
        Assert.Equal(["lp1", "qm1", "dr1", "lp2", "qm2"], withoutPrepBank);

        var prepBankOnly = ReviewQueueRules.SelectSession<string>(
            [], [], [], ["pb1", "pb2", "pb3", "pb4", "pb5", "pb6"]);
        Assert.Equal(["pb1", "pb2", "pb3", "pb4", "pb5"], prepBankOnly);
    }

    [Fact]
    public void Prep_bank_key_syntax_accepts_four_canonical_segments_only()
    {
        Assert.True(ReviewQueueRules.IsPrepBankKeySyntax(
            "dotnet-backend-engineer:dotnet.async-concurrency:junior:1"));
        Assert.True(ReviewQueueRules.IsPrepBankKeySyntax(
            "ai-engineer:ai.llm-mechanics:mid:1"));
        Assert.True(ReviewQueueRules.IsPrepBankKeySyntax(
            " ai-engineer:ai.llm-mechanics:senior:23 "));
        Assert.True(ReviewQueueRules.IsPrepBankKeySyntax(
            "cloud-solutions-architect:cloud.resilience-dr:architect:1"));
        var atLimit = $"p:c:junior:{new string('1', 200 - 11)}";
        Assert.Equal(200, atLimit.Length);
        Assert.True(ReviewQueueRules.IsPrepBankKeySyntax(atLimit));

        foreach (var malformed in new[]
                 {
                     null,
                     "",
                     "   ",
                     "a:b:junior",
                     "a:b:junior:1:extra",
                     "a:b::1",
                     ":b:junior:1",
                     "a:b:junior:",
                     "a b:c:junior:1",
                     "a:b :junior:1",
                     "a:b:Junior:1",
                     "a:b:principal:1",
                     "a:b:junior:0",
                     "a:b:junior:-1",
                     "a:b:junior:01",
                     "a:b:junior:1a",
                     "a:b:junior:1\n2",
                     $"p:c:junior:{new string('1', 200 - 10)}",
                 })
        {
            Assert.False(ReviewQueueRules.IsPrepBankKeySyntax(malformed), malformed ?? "<null>");
        }
    }

    [Fact]
    public void Prep_bank_canonical_key_echoes_trimmed_key_and_union_accepts_its_shape()
    {
        const string key = "dotnet-backend-engineer:dotnet.async-concurrency:junior:1";
        Assert.True(ReviewQueueRules.TryCanonicalizeItemKey("prep_bank", $" {key} ", out var canonical));
        Assert.Equal(key, canonical);
        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("prep_bank", "a:b:c", out _));
        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("prep_bank", "a:b:junior:1\nx", out _));
        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("drill", key, out _));
        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("prep_bank", "a:b:Junior:1", out _));

        Assert.True(ReviewQueueRules.IsValidItemKeySyntax(key));
        Assert.True(ReviewQueueRules.IsValidItemKeySyntax($" {key} "));
        Assert.False(ReviewQueueRules.IsValidItemKeySyntax("a:b:junior:0"));
        Assert.False(ReviewQueueRules.IsValidItemKeySyntax("a:b:Junior:1"));
        Assert.False(ReviewQueueRules.IsValidItemKeySyntax("a:b:junior:1:extra"));
    }

    [Fact]
    public void SelectSession_skips_exhausted_sources_and_returns_fewer_when_fewer_due()
    {
        var skewed = ReviewQueueRules.SelectSession(
            ["lp1"],
            [],
            ["dr1", "dr2", "dr3", "dr4", "dr5"],
            []);
        Assert.Equal(["lp1", "dr1", "dr2", "dr3", "dr4"], skewed);

        var fewer = ReviewQueueRules.SelectSession(["lp1"], ["qm1"], [], []);
        Assert.Equal(["lp1", "qm1"], fewer);

        Assert.Empty(ReviewQueueRules.SelectSession<string>([], [], [], []));
    }

    [Fact]
    public void IsFixedIntervalSuppressed_uses_completed_ge_latest_and_now_before_next_review()
    {
        var latest = Base.AddHours(-1);
        var next = Base.AddDays(2);

        Assert.True(ReviewQueueRules.IsFixedIntervalSuppressed(Base, latest, next, Base));
        Assert.True(ReviewQueueRules.IsFixedIntervalSuppressed(latest, latest, next, Base));
        Assert.False(ReviewQueueRules.IsFixedIntervalSuppressed(Base, latest, Base, Base));
        Assert.False(ReviewQueueRules.IsFixedIntervalSuppressed(Base, latest, next, next.AddMinutes(1)));
        Assert.False(ReviewQueueRules.IsFixedIntervalSuppressed(latest.AddTicks(-1), latest, next, Base));
    }

    [Fact]
    public void Learning_plan_due_and_completion_active_follow_computed_mastery_interval()
    {
        var evidence = new List<LearningEvidence>
        {
            new("interview", 80, Base),
            new("coding_lab", 75, Base.AddHours(1)),
        };
        var completedAt = Base.AddHours(1);
        var next = completedAt.AddDays(7);

        Assert.False(ReviewQueueRules.IsLearningPlanDue(evidence, next.AddTicks(-1), completedAt));
        Assert.True(ReviewQueueRules.IsLearningPlanCompletionActive(evidence, next.AddTicks(-1), completedAt));

        Assert.True(ReviewQueueRules.IsLearningPlanDue(evidence, next, completedAt));
        Assert.False(ReviewQueueRules.IsLearningPlanCompletionActive(evidence, next, completedAt));

        var later = next.AddMinutes(1);
        Assert.True(ReviewQueueRules.IsLearningPlanDue(evidence, later, completedAt));
        Assert.False(ReviewQueueRules.IsLearningPlanCompletionActive(evidence, later, completedAt));
    }

    [Fact]
    public void Learning_plan_completion_active_is_false_without_completion_and_no_evidence_is_not_due()
    {
        var evidence = new List<LearningEvidence> { new("interview", 80, Base) };

        Assert.False(ReviewQueueRules.IsLearningPlanCompletionActive(evidence, Base.AddDays(5), null));
        Assert.True(ReviewQueueRules.IsLearningPlanDue(evidence, Base.AddDays(1)));
        Assert.False(ReviewQueueRules.IsLearningPlanDue([], Base.AddDays(400)));
        Assert.False(ReviewQueueRules.IsLearningPlanDue([], Base, Base));
    }

    [Fact]
    public void Evidence_deletion_shortens_learning_plan_interval_ahead_of_stored_seven_day_expiry()
    {
        var completedAt = Base.AddHours(1);
        var storedSevenDayExpiry = completedAt.AddDays(7);
        var evidence = new List<LearningEvidence>
        {
            new("interview", 80, Base),
            new("coding_lab", 75, completedAt),
        };

        var withinSevenDays = completedAt.AddDays(2);
        Assert.False(ReviewQueueRules.IsLearningPlanDue(evidence, withinSevenDays, completedAt));
        Assert.True(ReviewQueueRules.IsLearningPlanCompletionActive(evidence, withinSevenDays, completedAt));
        Assert.True(withinSevenDays < storedSevenDayExpiry);

        var shortened = new List<LearningEvidence> { evidence[0] };
        Assert.True(ReviewQueueRules.IsLearningPlanDue(shortened, withinSevenDays, completedAt));
        Assert.False(ReviewQueueRules.IsLearningPlanCompletionActive(shortened, withinSevenDays, completedAt));
    }

    [Fact]
    public void Glossary_source_and_key_syntax_accept_lowercase_slugs_and_canonicalize_trimmed()
    {
        Assert.Equal("glossary", ReviewQueueRules.SourceGlossary);
        Assert.Equal("glossary", ReviewQueueRules.CanonicalizeSource(" glossary "));
        Assert.Null(ReviewQueueRules.CanonicalizeSource("Glossary"));

        Assert.True(ReviewQueueRules.IsGlossaryTermKeySyntax("async-await"));
        Assert.True(ReviewQueueRules.IsGlossaryTermKeySyntax("term-2"));
        Assert.True(ReviewQueueRules.IsGlossaryTermKeySyntax("a"));
        Assert.True(ReviewQueueRules.IsGlossaryTermKeySyntax($"a-{new string('b', 198)}"));
        var atLimit = new string('a', 200);
        Assert.True(ReviewQueueRules.IsGlossaryTermKeySyntax(atLimit));

        foreach (var malformed in new[]
                 {
                     null,
                     "",
                     "   ",
                     "Async-Await",
                     "GOT-IT",
                     "async await",
                     "async:await",
                     "-async",
                     "async-",
                     "async--await",
                     "a_b",
                     "a.b",
                     new string('a', 201),
                 })
        {
            Assert.False(ReviewQueueRules.IsGlossaryTermKeySyntax(malformed), malformed ?? "<null>");
        }

        Assert.True(ReviewQueueRules.TryCanonicalizeItemKey("glossary", " async-await ", out var key));
        Assert.Equal("async-await", key);
        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("glossary", "Async-Await", out _));
        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("glossary", "async:await", out _));
        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("prep_bank", "async-await", out _));

        Assert.True(ReviewQueueRules.IsValidItemKeySyntax("async-await"));
        Assert.True(ReviewQueueRules.IsValidItemKeySyntax(" a:drill "));
        Assert.True(ReviewQueueRules.IsValidItemKeySyntax("dotnet-backend-engineer:dotnet.async-concurrency:junior:1"));
        Assert.True(ReviewQueueRules.IsValidItemKeySyntax(PlanItemId.ToString("D")));
        Assert.False(ReviewQueueRules.IsValidItemKeySyntax("Async-Await"));
    }

    [Fact]
    public void SelectSession_five_sources_round_robins_with_glossary_last_and_caps_at_five()
    {
        var fiveSources = ReviewQueueRules.SelectSession(
            ["lp1", "lp2"],
            ["qm1", "qm2"],
            ["dr1", "dr2"],
            ["pb1", "pb2"],
            ["gl1", "gl2"]);
        Assert.Equal(["lp1", "qm1", "dr1", "pb1", "gl1"], fiveSources);

        var glossaryOnly = ReviewQueueRules.SelectSession<string>(
            [], [], [], [], ["gl1", "gl2", "gl3", "gl4", "gl5", "gl6"]);
        Assert.Equal(["gl1", "gl2", "gl3", "gl4", "gl5"], glossaryOnly);

        var exhausted = ReviewQueueRules.SelectSession(
            ["lp1"],
            [],
            [],
            ["pb1", "pb2"],
            ["gl1"]);
        Assert.Equal(["lp1", "pb1", "gl1", "pb2"], exhausted);

        var fourSources = ReviewQueueRules.SelectSession(
            ["lp1", "lp2"],
            ["qm1", "qm2"],
            ["dr1", "dr2"],
            ["pb1", "pb2"]);
        Assert.Equal(["lp1", "qm1", "dr1", "pb1", "lp2"], fourSources);

        var counts = new ReviewSourceCounts(1, 2, 3, 4, 5, 0, 0, 0, 15);
        Assert.Equal(5, counts.Glossary);
        Assert.Equal(0, counts.CodingAttempt);
        Assert.Equal(0, counts.PracticeDrill);
        Assert.Equal(15, counts.Total);
    }

    [Fact]
    public void Explain_back_source_canonicalizes()
    {
        Assert.Equal("explain_back", ReviewQueueRules.SourceExplainBack);
        Assert.Equal("explain_back", ReviewQueueRules.CanonicalizeSource(" explain_back "));
        Assert.Null(ReviewQueueRules.CanonicalizeSource("Explain_Back"));
    }

    [Fact]
    public void Explain_back_prompt_id_rule()
    {
        Assert.True(ReviewQueueRules.IsCanonicalExplainBackPromptId("e1"));
        Assert.True(ReviewQueueRules.IsCanonicalExplainBackPromptId("e2"));
        Assert.True(ReviewQueueRules.IsCanonicalExplainBackPromptId("e10"));

        foreach (var invalid in new[]
                 {
                     null,
                     "",
                     "e",
                     "e0",
                     "e01",
                     "q1",
                     "E1",
                     "e1a",
                     "e" + new string('1', 20),
                 })
        {
            Assert.False(ReviewQueueRules.IsCanonicalExplainBackPromptId(invalid), invalid ?? "<null>");
        }
    }

    [Fact]
    public void Explain_back_key_canonicalizes()
    {
        var lessonId = LessonId.ToString("D").ToLowerInvariant();
        Assert.True(ReviewQueueRules.TryCanonicalizeItemKey(
            "explain_back",
            $"{LessonId.ToString("D").ToUpperInvariant()}:e1",
            out var key));
        Assert.Equal($"{lessonId}:e1", key);

        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("explain_back", $"{lessonId}:q1", out _));
        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("explain_back", "not-a-guid:e1", out _));
        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("explain_back", lessonId, out _));
        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("explain_back", $"{lessonId}:e1:extra", out _));
    }

    [Fact]
    public void Session_round_robin_includes_explain_back_last()
    {
        var sixSources = ReviewQueueRules.SelectSession(
            ["lp1"],
            ["qm1"],
            ["dr1"],
            ["pb1"],
            ["gl1"],
            ["x1"]);
        Assert.Equal(["lp1", "qm1", "dr1", "pb1", "gl1"], sixSources);

        var capped = ReviewQueueRules.SelectSession(
            [],
            [],
            [],
            [],
            ["g1"],
            ["x1", "x2", "x3"]);
        Assert.Equal(["g1", "x1", "x2", "x3"], capped);

        var explainBackOnly = ReviewQueueRules.SelectSession<string>(
            [], [], [], [], [], ["x1", "x2", "x3", "x4", "x5", "x6", "x7"]);
        Assert.Equal(["x1", "x2", "x3", "x4", "x5"], explainBackOnly);
    }

    [Fact]
    public void Weak_evidence_sources_canonicalize()
    {
        Assert.Equal("coding_attempt", ReviewQueueRules.SourceCodingAttempt);
        Assert.Equal("coding_attempt", ReviewQueueRules.CanonicalizeSource(" coding_attempt "));
        Assert.Null(ReviewQueueRules.CanonicalizeSource("Coding_Attempt"));
        Assert.Equal("practice_drill", ReviewQueueRules.SourcePracticeDrill);
        Assert.Equal("practice_drill", ReviewQueueRules.CanonicalizeSource(" practice_drill "));
        Assert.Null(ReviewQueueRules.CanonicalizeSource("Practice_Drill"));
    }

    [Fact]
    public void Coding_attempt_key_requires_two_non_whitespace_segments_and_preserves_case()
    {
        Assert.Equal("dotnet:distinct-in-order", ReviewQueueRules.CodingAttemptKey("dotnet", "distinct-in-order"));
        Assert.True(ReviewQueueRules.TryCanonicalizeItemKey(
            "coding_attempt",
            " dotnet:distinct-in-order ",
            out var key));
        Assert.Equal("dotnet:distinct-in-order", key);

        foreach (var invalid in new[] { "dotnet", "a:b:c", "dotnet: x", ":x" })
        {
            Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("coding_attempt", invalid, out _), invalid);
        }
    }

    [Fact]
    public void Practice_drill_key_canonicalizes_a_guid_to_lowercase_d()
    {
        var uppercase = LessonId.ToString("D").ToUpperInvariant();
        Assert.True(ReviewQueueRules.TryCanonicalizeItemKey("practice_drill", uppercase, out var key));
        Assert.Equal(LessonId.ToString("D").ToLowerInvariant(), key);
        Assert.Equal(key, ReviewQueueRules.PracticeDrillKey(LessonId));

        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("practice_drill", "not-a-guid", out _));
        Assert.False(ReviewQueueRules.TryCanonicalizeItemKey("practice_drill", $"{{{uppercase}}}:x", out _));
    }

    [Fact]
    public void SelectSession_eight_sources_round_robins_in_order_and_caps_at_five()
    {
        var allEight = ReviewQueueRules.SelectSession(
            ["lp"],
            ["qm"],
            ["dr"],
            ["pb"],
            ["gl"],
            ["x"],
            ["ca"],
            ["pd"],
            maxItems: 8);
        Assert.Equal(["lp", "qm", "dr", "pb", "gl", "x", "ca", "pd"], allEight);

        var capped = ReviewQueueRules.SelectSession(
            ["lp"],
            ["qm"],
            ["dr"],
            ["pb"],
            ["gl"],
            ["x"],
            ["ca"],
            ["pd"]);
        Assert.Equal(["lp", "qm", "dr", "pb", "gl"], capped);

        var weakOnly = ReviewQueueRules.SelectSession<string>(
            [],
            [],
            [],
            [],
            [],
            [],
            ["ca1", "ca2", "ca3"],
            ["pd1", "pd2", "pd3"]);
        Assert.Equal(["ca1", "pd1", "ca2", "pd2", "ca3"], weakOnly);
    }

    [Fact]
    public void Older_select_session_overloads_still_match_their_source_order()
    {
        Assert.Equal(
            ["lp", "qm", "dr", "pb"],
            ReviewQueueRules.SelectSession(["lp"], ["qm"], ["dr"], ["pb"]));
        Assert.Equal(
            ["lp", "qm", "dr", "pb", "gl"],
            ReviewQueueRules.SelectSession(["lp"], ["qm"], ["dr"], ["pb"], ["gl"]));
        Assert.Equal(
            ["lp", "qm", "dr", "pb", "gl"],
            ReviewQueueRules.SelectSession(["lp"], ["qm"], ["dr"], ["pb"], ["gl"], ["x"]));
    }

    [Fact]
    public void IsWeakPracticeDrillEvaluation_uses_assessed_scores_only_below_mean_seven()
    {
        Assert.True(ReviewQueueRules.IsWeakPracticeDrillEvaluation(DimensionsJson((6, true), (7, true))));
        Assert.False(ReviewQueueRules.IsWeakPracticeDrillEvaluation(DimensionsJson((7, true), (7, true))));
        Assert.True(ReviewQueueRules.IsWeakPracticeDrillEvaluation(DimensionsJson((10, true), (3, true))));
        Assert.True(ReviewQueueRules.IsWeakPracticeDrillEvaluation(DimensionsJson((6, true), (null, false))));
        Assert.False(ReviewQueueRules.IsWeakPracticeDrillEvaluation(DimensionsJson((2, false), (8, true))));
        Assert.False(ReviewQueueRules.IsWeakPracticeDrillEvaluation(DimensionsJson((0, true), (8, true))));
        Assert.True(ReviewQueueRules.IsWeakPracticeDrillEvaluation(DimensionsJson((11, true), (6, true))));
        Assert.False(ReviewQueueRules.IsWeakPracticeDrillEvaluation(DimensionsJson((0, true), (11, true))));
    }

    [Fact]
    public void IsWeakPracticeDrillEvaluation_rejects_null_malformed_and_wrong_shape_json()
    {
        foreach (var invalid in new[]
                 {
                     null,
                     "",
                     "   ",
                     "null",
                     "{}",
                     "[]",
                     "\"text\"",
                     """{"dimensions":null}""",
                     """{"dimensions":"x"}""",
                     """{"dimensions":[{"assessed":null}]}""",
                 })
        {
            Assert.False(ReviewQueueRules.IsWeakPracticeDrillEvaluation(invalid), invalid ?? "<null>");
        }

        Assert.True(ReviewQueueRules.IsWeakPracticeDrillEvaluation(
            """{"dimensions":[null,{"key":"k","displayName":"K","score":3,"assessed":true,"evidence":""}]}"""));
    }

    // 00:00 Manila on the n-th day counted from December 1 (53 is January 22). Base is 20:00 Manila on the 18th.
    private static DateTimeOffset ManilaDay(int day) =>
        new DateTimeOffset(2026, 11, 29, 16, 0, 0, TimeSpan.Zero).AddDays(day);

    [Fact]
    public void Coding_rating_needs_practice_returns_to_the_first_step_due_tomorrow()
    {
        var schedule = ReviewQueueRules.ScheduleCodingRating(false, Base, Base.AddDays(9), 3);

        Assert.Equal(new ReviewSchedule(ManilaDay(19), 0), schedule);
    }

    [Fact]
    public void Coding_rating_first_got_it_starts_at_step_one()
    {
        var schedule = ReviewQueueRules.ScheduleCodingRating(true, Base, null, 0);

        Assert.Equal(new ReviewSchedule(ManilaDay(21), 1), schedule);
    }

    [Theory]
    [InlineData(-1, 1, 2, 25)] // due in the past: one step up, 7 days
    [InlineData(0, 1, 2, 25)] // due exactly now counts as due
    [InlineData(-1, 4, 4, 53)] // last step stays last, 35 days
    [InlineData(1, 2, 2, 25)] // not yet due: same step, counted from today
    [InlineData(1, 0, 0, 19)]
    public void Coding_rating_got_it_climbs_only_when_the_item_is_due(
        int nextReviewDaysFromNow, int step, int expectedStep, int expectedDecemberDay)
    {
        var schedule = ReviewQueueRules.ScheduleCodingRating(true, Base, Base.AddDays(nextReviewDaysFromNow), step);

        Assert.Equal(expectedStep, schedule.Step);
        Assert.Equal(ManilaDay(expectedDecemberDay), schedule.DueAt);
    }

    [Fact]
    public void Coding_due_at_keeps_the_failed_rule_for_a_run_that_did_not_pass()
    {
        var next = Base.AddDays(2);

        // No completion, or one older than the run: due since the run.
        Assert.Equal(Base, ReviewQueueRules.CodingDueAt(false, null, Base, null, null));
        Assert.Equal(Base, ReviewQueueRules.CodingDueAt(false, null, Base, Base.AddMinutes(-1), next));
        // Reviewed since the run: waits for the next date.
        Assert.Equal(next, ReviewQueueRules.CodingDueAt(false, null, Base, Base, next));
    }

    [Fact]
    public void Coding_due_at_follows_the_completion_for_a_passed_rated_run_and_ignores_an_unrated_one()
    {
        var next = Base.AddDays(2);

        Assert.Equal(next, ReviewQueueRules.CodingDueAt(true, "got-it", Base, Base, next));
        // A review action after the rating moves the date; the item still follows the completion.
        Assert.Equal(next, ReviewQueueRules.CodingDueAt(true, "needs-practice", Base, Base.AddDays(1), next));
        Assert.Null(ReviewQueueRules.CodingDueAt(true, null, Base, Base.AddMinutes(-1), next));
        Assert.Null(ReviewQueueRules.CodingDueAt(true, "got-it", Base, null, null));
    }

    private static string DimensionsJson(params (int? Score, bool Assessed)[] dimensions)
    {
        var entries = dimensions.Select(dimension =>
        {
            var score = dimension.Score is { } value
                ? value.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : "null";
            var assessed = dimension.Assessed ? "true" : "false";
            return $$"""{"key":"k","displayName":"K","score":{{score}},"assessed":{{assessed}},"evidence":""}""";
        });
        return $$"""{"dimensions":[{{string.Join(",", entries)}}]}""";
    }
}
