namespace InterviewCoach.Application.Progress;

public sealed record ReviewQueueView(
    string Today,
    int TotalCount,
    IReadOnlyList<ReviewItemView> Items,
    ReviewSourceCounts Counts,
    DateTimeOffset? NextReviewAt);

public sealed record ReviewSourceCounts(int LearningPlan, int QuizMiss, int Drill, int PrepBank, int Total);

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
    string? QuizQuestionId);

public sealed record ReviewCompletionInput(string? Source, string? ItemKey);

public sealed record ReviewCompletionView(
    string Source,
    string ItemKey,
    DateTimeOffset CompletedAt,
    DateTimeOffset NextReviewAt);

public static class ReviewQueueErrors
{
    public static readonly (int Status, string Code, string Detail) ReviewItemNotFound =
        (404, "REVIEW_ITEM_NOT_FOUND", "Review item not found.");
}
