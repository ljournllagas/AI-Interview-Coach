using System.Globalization;
using System.Text.Json;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Drills;
using InterviewCoach.Domain.Glossary;
using InterviewCoach.Domain.PrepBank;

namespace InterviewCoach.Application.Progress;

public sealed record ReviewSchedule(DateTimeOffset DueAt, int Step);

public static class ReviewQueueRules
{
    private static readonly JsonSerializerOptions EvaluationJsonOptions = new(JsonSerializerDefaults.Web);

    public const string SourceLearningPlan = "learning_plan";

    public const string SourceQuizMiss = "quiz_miss";

    public const string SourceDrill = "drill";

    public const string SourcePrepBank = "prep_bank";

    public const string SourceGlossary = "glossary";

    public const string SourceExplainBack = "explain_back";

    public const string SourceCodingAttempt = "coding_attempt";

    public const string SourcePracticeDrill = "practice_drill";

    public const int MaxSessionItems = 5;

    public const string OutcomeSkip = "skip";

    public const string OutcomeRecalled = "recalled";

    public const string OutcomeMissed = "missed";

    /// <summary>
    /// Expanding spaced-review ladder in Manila calendar days (D-136). A recalled item moves one step up,
    /// a missed item resets to step 0 and a skip keeps its step.
    /// </summary>
    public static readonly IReadOnlyList<int> LadderDays = [1, 3, 7, 16, 35];

    public const int SkipDays = 1;

    public static int MaxStep => LadderDays.Count - 1;

    /// <summary>The legacy fixed "Mark reviewed" interval, kept for requests that send no outcome or rating.</summary>
    public static TimeSpan WeakReviewInterval => LearningPlanRules.ReviewInterval(2, null);

    private static readonly TimeSpan ManilaOffset = TimeSpan.FromHours(8);

    public static string ManilaToday(DateTimeOffset now) =>
        now.ToOffset(ManilaOffset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static int ClampStep(int step) => Math.Clamp(step, 0, MaxStep);

    public static int NextStep(int baseStep, bool recalled) =>
        recalled ? Math.Min(ClampStep(baseStep) + 1, MaxStep) : 0;

    /// <summary>Start (00:00 Manila, returned in UTC) of the Manila calendar day <paramref name="days"/> after <paramref name="from"/>'s day.</summary>
    public static DateTimeOffset ManilaDayStartAfter(DateTimeOffset from, int days)
    {
        var local = from.ToOffset(ManilaOffset);
        var dayStart = new DateTimeOffset(local.Year, local.Month, local.Day, 0, 0, 0, ManilaOffset);
        return dayStart.AddDays(days).ToUniversalTime();
    }

    public static DateTimeOffset LadderDueAt(DateTimeOffset from, int step) =>
        ManilaDayStartAfter(from, LadderDays[ClampStep(step)]);

    public static DateTimeOffset SkipUntil(DateTimeOffset now) => ManilaDayStartAfter(now, SkipDays);

    /// <summary>
    /// Schedules a self-rated recall item (Interview Drill, Prep Bank question or Glossary term) from its
    /// latest rating and its review completion, if any. A completion at or after the rating already holds
    /// the item's schedule. A newer rating made outside Today's review is a fresh outcome: a miss is due at
    /// once, as before the ladder; a recall is due one step above the completion's step. Ratings outside
    /// Today's review never store a step, so only reviews in Today's review climb the ladder.
    /// </summary>
    public static ReviewSchedule ScheduleRated(
        bool recalled,
        DateTimeOffset ratedAt,
        DateTimeOffset? completedAt,
        DateTimeOffset? completionNextReviewAt,
        int completionStep)
    {
        if (completedAt is { } completed
            && completionNextReviewAt is { } next
            && completed >= ratedAt)
        {
            return new ReviewSchedule(next, ClampStep(completionStep));
        }

        if (!recalled)
        {
            return new ReviewSchedule(ratedAt, 0);
        }

        var step = NextStep(completedAt is null ? 0 : completionStep, recalled: true);
        return new ReviewSchedule(LadderDueAt(ratedAt, step), step);
    }

    /// <summary>
    /// The step an attempt-based item (quiz miss, Explain It Back) starts from: the completion's step when
    /// the completion covers the latest attempt, otherwise 0 because a newer failed attempt is a fresh miss.
    /// </summary>
    public static int AttemptBaseStep(DateTimeOffset latestAttemptAt, DateTimeOffset? completedAt, int completionStep) =>
        completedAt is { } completed && completed >= latestAttemptAt ? ClampStep(completionStep) : 0;

    /// <summary>The schedule a self-rating of a passed Coding Lab run writes to its item (D-152).</summary>
    public static ReviewSchedule ScheduleCodingRating(
        bool gotIt,
        DateTimeOffset now,
        DateTimeOffset? completionNextReviewAt,
        int completionStep)
    {
        if (!gotIt)
        {
            // The run was just practised, so it comes back tomorrow, as a miss in Today's review does.
            return new ReviewSchedule(LadderDueAt(now, 0), 0);
        }

        // A first recall starts at step one; after that only an item that is due climbs.
        var step = completionNextReviewAt is not { } next
            ? 1
            : next <= now ? NextStep(completionStep, recalled: true) : ClampStep(completionStep);
        return new ReviewSchedule(LadderDueAt(now, step), step);
    }

    /// <summary>
    /// When the Coding Lab item of this latest attempt is due, or null when it is not in Today's review: a passed
    /// run that is not rated. A passed rated run follows its completion; any other run keeps the D-124 rule.
    /// </summary>
    public static DateTimeOffset? CodingDueAt(
        bool passed,
        string? rating,
        DateTimeOffset attemptAt,
        DateTimeOffset? completedAt,
        DateTimeOffset? completionNextReviewAt)
    {
        if (passed)
        {
            return rating is null ? null : completionNextReviewAt;
        }

        return completedAt >= attemptAt && completionNextReviewAt is { } next ? next : attemptAt;
    }

    public static string? CanonicalizeOutcome(string? outcome)
    {
        var trimmed = outcome?.Trim();
        return trimmed is OutcomeSkip or OutcomeRecalled or OutcomeMissed ? trimmed : null;
    }

    /// <summary>Sources whose review rating is a stored self-rating rather than an outcome.</summary>
    public static bool IsRatedSource(string source) =>
        source is SourceDrill or SourcePrepBank or SourceGlossary;

    /// <summary>Sources that take a recalled or missed outcome from in-place recall in Today's review.</summary>
    public static bool IsOutcomeSource(string source) =>
        source is SourceQuizMiss or SourceExplainBack;

    /// <summary>Sources that can be skipped for today.</summary>
    public static bool IsSkippableSource(string source) =>
        source is not SourceLearningPlan && CanonicalizeSource(source) is not null;

    /// <summary>True when the rating is a successful recall for its source (anything but Needs practice).</summary>
    public static bool IsRecalledRating(string source, string? rating) =>
        source switch
        {
            SourceDrill => rating is InterviewDrillRatings.Solid or InterviewDrillRatings.Strong,
            SourcePrepBank => rating is PrepBankRatings.GotIt,
            SourceGlossary => rating is GlossaryTermRatings.GotIt,
            _ => false,
        };

    public static bool IsValidRating(string source, string? rating) =>
        source switch
        {
            SourceDrill => InterviewDrillRatings.IsValid(rating),
            SourcePrepBank => PrepBankRatings.IsValid(rating),
            SourceGlossary => rating is GlossaryTermRatings.NeedsPractice or GlossaryTermRatings.GotIt,
            _ => false,
        };

    public static bool IsFixedIntervalSuppressed(
        DateTimeOffset completedAt,
        DateTimeOffset latestTimestamp,
        DateTimeOffset nextReviewAt,
        DateTimeOffset now) =>
        completedAt >= latestTimestamp && now < nextReviewAt;

    public static bool IsLearningPlanDue(
        IReadOnlyList<LearningEvidence> evidence,
        DateTimeOffset now,
        DateTimeOffset? lastReviewedAt = null) =>
        LearningPlanRules.ComputeMastery(evidence, now, lastReviewedAt).ReviewDue;

    public static bool IsLearningPlanCompletionActive(
        IReadOnlyList<LearningEvidence> evidence,
        DateTimeOffset now,
        DateTimeOffset? completedAt) =>
        completedAt is not null && !LearningPlanRules.ComputeMastery(evidence, now, completedAt).ReviewDue;

    public static string LearningPlanKey(Guid id) => id.ToString("D").ToLowerInvariant();

    public static string QuizMissKey(Guid lessonId, string questionId) =>
        $"{lessonId.ToString("D").ToLowerInvariant()}:{questionId}";

    public static string DrillKey(string profileKey, string drillId) => $"{profileKey}:{drillId}";

    public static string ExplainBackKey(Guid lessonId, string promptId) =>
        $"{lessonId.ToString("D").ToLowerInvariant()}:{promptId}";

    public static string CodingAttemptKey(string profileKey, string challengeKey) =>
        $"{profileKey}:{challengeKey}";

    public static string PracticeDrillKey(Guid drillId) => drillId.ToString("D").ToLowerInvariant();

    public static bool IsWeakPracticeDrillEvaluation(string? evaluationJson)
    {
        if (string.IsNullOrWhiteSpace(evaluationJson))
        {
            return false;
        }

        PracticeDrillEvaluationView? evaluation;
        try
        {
            evaluation = JsonSerializer.Deserialize<PracticeDrillEvaluationView>(
                evaluationJson,
                EvaluationJsonOptions);
        }
        catch (JsonException)
        {
            return false;
        }

        if (evaluation?.Dimensions is null)
        {
            return false;
        }

        var count = 0;
        var sum = 0;
        foreach (var dimension in evaluation.Dimensions)
        {
            if (dimension is null
                || !dimension.Assessed
                || dimension.Score is not (>= 1 and <= 10))
            {
                continue;
            }

            sum += dimension.Score.Value;
            count++;
        }

        return count > 0 && sum < 7 * count;
    }

    public static string? CanonicalizeSource(string? source)
    {
        var trimmed = source?.Trim();
        return trimmed is SourceLearningPlan
            or SourceQuizMiss
            or SourceDrill
            or SourcePrepBank
            or SourceGlossary
            or SourceExplainBack
            or SourceCodingAttempt
            or SourcePracticeDrill
            ? trimmed
            : null;
    }

    public static bool IsGlossaryTermKeySyntax(string? itemKey)
    {
        var trimmed = itemKey?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > 200)
        {
            return false;
        }

        return trimmed.Split('-').All(segment =>
            segment.Length > 0
            && segment.All(character => character is (>= 'a' and <= 'z') or (>= '0' and <= '9')));
    }

    public static bool IsPrepBankKeySyntax(string? itemKey)
    {
        var trimmed = itemKey?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > 200)
        {
            return false;
        }

        var segments = trimmed.Split(':');
        if (segments.Length != 4
            || segments.Any(segment => !IsSegmentToken(segment))
            || segments[2] is not ("junior" or "mid" or "senior" or "architect"))
        {
            return false;
        }

        return IsPositiveIntegerSegment(segments[3]);
    }

    public static bool IsCanonicalQuestionId(string? questionId)
    {
        if (questionId is not { Length: >= 2 } || questionId[0] != 'q' || questionId[1] is < '1' or > '9')
        {
            return false;
        }

        for (var index = 2; index < questionId.Length; index++)
        {
            if (questionId[index] is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }

    public static bool IsCanonicalExplainBackPromptId(string? promptId)
    {
        if (promptId is not { Length: >= 2 and <= 20 } || promptId[0] != 'e' || promptId[1] is < '1' or > '9')
        {
            return false;
        }

        for (var index = 2; index < promptId.Length; index++)
        {
            if (promptId[index] is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }

    public static bool IsValidItemKeySyntax(string? itemKey)
    {
        var trimmed = itemKey?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return false;
        }

        if (TryParseGuidSegment(trimmed, out _))
        {
            return true;
        }

        return TrySplitTwoSegments(trimmed, out _, out _)
            || IsPrepBankKeySyntax(trimmed)
            || IsGlossaryTermKeySyntax(trimmed);
    }

    public static bool TryCanonicalizeItemKey(string? source, string? itemKey, out string canonicalKey)
    {
        canonicalKey = string.Empty;
        var trimmedSource = source?.Trim();
        var trimmedKey = itemKey?.Trim();
        if (string.IsNullOrEmpty(trimmedSource) || string.IsNullOrEmpty(trimmedKey))
        {
            return false;
        }

        switch (trimmedSource)
        {
            case SourceLearningPlan:
                if (!TryParseGuidSegment(trimmedKey, out var planId))
                {
                    return false;
                }

                canonicalKey = LearningPlanKey(planId);
                return true;

            case SourceQuizMiss:
                if (!TrySplitTwoSegments(trimmedKey, out var lessonSegment, out var questionId)
                    || !TryParseGuidSegment(lessonSegment, out var lessonId)
                    || !IsCanonicalQuestionId(questionId))
                {
                    return false;
                }

                canonicalKey = QuizMissKey(lessonId, questionId);
                return true;

            case SourceDrill:
                if (!TrySplitTwoSegments(trimmedKey, out var profileKey, out var drillId))
                {
                    return false;
                }

                canonicalKey = DrillKey(profileKey, drillId);
                return true;

            case SourcePrepBank:
                if (!IsPrepBankKeySyntax(trimmedKey))
                {
                    return false;
                }

                canonicalKey = trimmedKey;
                return true;

            case SourceGlossary:
                if (!IsGlossaryTermKeySyntax(trimmedKey))
                {
                    return false;
                }

                canonicalKey = trimmedKey;
                return true;

            case SourceExplainBack:
                if (!TrySplitTwoSegments(trimmedKey, out var explainBackLessonSegment, out var promptId)
                    || !TryParseGuidSegment(explainBackLessonSegment, out var explainBackLessonId)
                    || !IsCanonicalExplainBackPromptId(promptId))
                {
                    return false;
                }

                canonicalKey = ExplainBackKey(explainBackLessonId, promptId);
                return true;

            case SourceCodingAttempt:
                if (!TrySplitTwoSegments(trimmedKey, out var codingProfileKey, out var challengeKey))
                {
                    return false;
                }

                canonicalKey = CodingAttemptKey(codingProfileKey, challengeKey);
                return true;

            case SourcePracticeDrill:
                if (!TryParseGuidSegment(trimmedKey, out var practiceDrillId))
                {
                    return false;
                }

                canonicalKey = PracticeDrillKey(practiceDrillId);
                return true;

            default:
                return false;
        }
    }

    public static IReadOnlyList<T> SelectSession<T>(
        IReadOnlyList<T> learningPlan,
        IReadOnlyList<T> quizMiss,
        IReadOnlyList<T> drill,
        IReadOnlyList<T> prepBank,
        int maxItems = MaxSessionItems) =>
        SelectSession(learningPlan, quizMiss, drill, prepBank, Array.Empty<T>(), maxItems);

    public static IReadOnlyList<T> SelectSession<T>(
        IReadOnlyList<T> learningPlan,
        IReadOnlyList<T> quizMiss,
        IReadOnlyList<T> drill,
        IReadOnlyList<T> prepBank,
        IReadOnlyList<T> glossary,
        int maxItems = MaxSessionItems) =>
        SelectSession(learningPlan, quizMiss, drill, prepBank, glossary, Array.Empty<T>(), maxItems);

    public static IReadOnlyList<T> SelectSession<T>(
        IReadOnlyList<T> learningPlan,
        IReadOnlyList<T> quizMiss,
        IReadOnlyList<T> drill,
        IReadOnlyList<T> prepBank,
        IReadOnlyList<T> glossary,
        IReadOnlyList<T> explainBack,
        int maxItems = MaxSessionItems) =>
        SelectSession(
            learningPlan,
            quizMiss,
            drill,
            prepBank,
            glossary,
            explainBack,
            Array.Empty<T>(),
            Array.Empty<T>(),
            maxItems);

    public static IReadOnlyList<T> SelectSession<T>(
        IReadOnlyList<T> learningPlan,
        IReadOnlyList<T> quizMiss,
        IReadOnlyList<T> drill,
        IReadOnlyList<T> prepBank,
        IReadOnlyList<T> glossary,
        IReadOnlyList<T> explainBack,
        IReadOnlyList<T> codingAttempt,
        IReadOnlyList<T> practiceDrill,
        int maxItems = MaxSessionItems)
    {
        IReadOnlyList<T>[] sources =
        [
            learningPlan,
            quizMiss,
            drill,
            prepBank,
            glossary,
            explainBack,
            codingAttempt,
            practiceDrill,
        ];
        var indices = new int[sources.Length];
        var selected = new List<T>(maxItems);
        var progressed = true;
        while (selected.Count < maxItems && progressed)
        {
            progressed = false;
            for (var sourceIndex = 0; sourceIndex < sources.Length && selected.Count < maxItems; sourceIndex++)
            {
                if (indices[sourceIndex] < sources[sourceIndex].Count)
                {
                    selected.Add(sources[sourceIndex][indices[sourceIndex]]);
                    indices[sourceIndex]++;
                    progressed = true;
                }
            }
        }

        return selected;
    }

    private static bool TrySplitTwoSegments(string value, out string first, out string second)
    {
        first = string.Empty;
        second = string.Empty;
        var colon = value.IndexOf(':');
        if (colon <= 0)
        {
            return false;
        }

        first = value[..colon];
        second = value[(colon + 1)..];
        return IsSegmentToken(first) && IsSegmentToken(second);
    }

    private static bool IsSegmentToken(string value) =>
        value.Length > 0 && !value.Any(character => char.IsWhiteSpace(character) || character == ':');

    private static bool IsPositiveIntegerSegment(string value)
    {
        if (value.Length == 0 || value[0] is < '1' or > '9')
        {
            return false;
        }

        for (var index = 1; index < value.Length; index++)
        {
            if (value[index] is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryParseGuidSegment(string segment, out Guid id)
    {
        id = default;
        if (segment.Length == 0 || segment.Any(char.IsWhiteSpace))
        {
            return false;
        }

        return Guid.TryParse(segment, out id);
    }
}
