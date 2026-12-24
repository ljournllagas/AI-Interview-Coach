namespace InterviewCoach.Application.Progress;

public sealed record ReviewQueueView(
    string Today,
    int TotalCount,
    IReadOnlyList<ReviewItemView> Items,
    ReviewSourceCounts Counts,
    DateTimeOffset? NextReviewAt,
    bool HasReviewHistory = false);

public sealed record ReviewSourceCounts(
    int LearningPlan,
    int QuizMiss,
    int Drill,
    int PrepBank,
    int Glossary,
    int ExplainBack,
    int CodingAttempt,
    int PracticeDrill,
    int Total);

public sealed record ReviewItemView(
    string Source,
    string ItemKey,
    string? ProfileKey,
    string? ProfileDisplayName,
    string? CompetencyKey,
    string? CompetencyDisplayName,
    string Title,
    string Description,
    DateTimeOffset DueAt,
    string? DrillId,
    Guid? StudyWorkspaceId,
    Guid? StudyLessonId,
    string? QuizQuestionId,
    ReviewQuizQuestionView? QuizQuestion = null,
    ReviewPrepBankContentView? PrepBankContent = null,
    string? ExplainBackPromptId = null,
    ReviewExplainBackContentView? ExplainBackContent = null,
    string? CodingChallengeKey = null,
    Guid? PracticeDrillId = null,
    Guid? PracticeDrillSourceInterviewId = null,
    Guid? PracticeDrillSourceJobDescriptionId = null,
    ReviewGlossaryContentView? GlossaryContent = null);

public sealed record ReviewQuizQuestionView(string Prompt, IReadOnlyList<string> Options);

public sealed record ReviewExplainBackContentView(string Prompt, IReadOnlyList<string> KeyPoints, string ModelAnswer);

public sealed record ReviewGlossaryContentView(string Definition, string? Example);

public sealed record ReviewPrepBankSourceView(string Title, string Publisher, string Url);

public sealed record ReviewPrepBankContentView(
    string ModelAnswer,
    string RubricSignal,
    ReviewPrepBankSourceView Source);

/// <summary>
/// Records one Today's review action. With no <paramref name="Outcome"/> and no <paramref name="Rating"/> it is the
/// legacy fixed-interval "Mark reviewed". <paramref name="Outcome"/> is <c>skip</c> (any source but learning plan),
/// or <c>recalled</c>/<c>missed</c> (quiz miss, Explain It Back). <paramref name="Rating"/> is the self-rating for
/// an Interview Drill, Prep Bank question or Glossary term and also saves that rating.
/// </summary>
public sealed record ReviewCompletionInput(string? Source, string? ItemKey, string? Outcome = null, string? Rating = null);

public sealed record ReviewCompletionView(
    string Source,
    string ItemKey,
    DateTimeOffset CompletedAt,
    DateTimeOffset NextReviewAt,
    int Step = 0);

public static class ReviewQueueErrors
{
    public static readonly (int Status, string Code, string Detail) ReviewItemNotFound =
        (404, "REVIEW_ITEM_NOT_FOUND", "Review item not found.");
}
