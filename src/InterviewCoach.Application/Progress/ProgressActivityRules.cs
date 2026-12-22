namespace InterviewCoach.Application.Progress;

public static class ProgressActivityRules
{
    public const int MaxTimelineItems = 20;

    public static readonly TimeSpan ManilaOffset = TimeSpan.FromHours(8);

    public const string TypeReviewCompleted = "review_completed";

    public const string TypeLessonCompleted = "lesson_completed";

    public const string TypeQuizAttempt = "quiz_attempt";

    public const string TypeDrillRated = "drill_rated";

    public const string TypePrepBankRated = "prep_bank_rated";

    public const string TypeGlossaryRated = "glossary_rated";

    public const string TypeCodingAttempt = "coding_attempt";

    public const string TypePracticeDrillStarted = "practice_drill_started";

    public const string TypeInterviewEnded = "interview_ended";

    public static readonly IReadOnlyList<string> KnownTypes =
    [
        TypeReviewCompleted,
        TypeLessonCompleted,
        TypeQuizAttempt,
        TypeDrillRated,
        TypePrepBankRated,
        TypeGlossaryRated,
        TypeCodingAttempt,
        TypePracticeDrillStarted,
        TypeInterviewEnded,
    ];

    public static (DateTimeOffset WeekStart, DateTimeOffset WeekEnd) ManilaWeek(DateTimeOffset now)
    {
        var local = now.ToOffset(ManilaOffset);
        var daysSinceMonday = ((int)local.DayOfWeek + 6) % 7;
        var weekStart = new DateTimeOffset(
            local.Year,
            local.Month,
            local.Day,
            0,
            0,
            0,
            ManilaOffset).AddDays(-daysSinceMonday);
        return (weekStart, weekStart.AddDays(7));
    }

    public static string EventId(string type, Guid recordId) => $"{type}:{recordId:D}";

    public static string ReviewHref() => "/review";

    public static string LessonHref(Guid workspaceId, Guid lessonId) =>
        $"/study/{workspaceId:D}#study-lesson-{lessonId:D}";

    public static string DrillHref(string profileKey, string drillId) =>
        $"/drills?profile={Escape(profileKey)}&drill={Escape(drillId)}";

    public static string PrepBankHref(string profileKey, string competencyKey, string questionId) =>
        $"/drills?profile={Escape(profileKey)}&competency={Escape(competencyKey)}&question={Escape(questionId)}#prep-bank";

    public static string GlossaryHref(string termId) => $"/glossary?practice={Escape(termId)}";

    public static string CodingHref(string challengeKey) =>
        $"/coding?challenge={Escape(challengeKey)}#challenge-{Escape(challengeKey)}";

    public static string PracticeDrillHref(Guid drillId) => $"/practice/{drillId:D}";

    public static string InterviewHref(Guid interviewId) => $"/interviews/{interviewId:D}";

    private static string Escape(string value) => Uri.EscapeDataString(value);
}
