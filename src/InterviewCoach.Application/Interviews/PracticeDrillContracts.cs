namespace InterviewCoach.Application.Interviews;

public sealed record PracticeDrillEvaluationView(
    IReadOnlyList<EvaluationDimension> Dimensions,
    string[] Strengths,
    string[] Weaknesses,
    string ImprovedAnswer,
    StarView? Star = null);

public sealed record PracticeDrillOriginalView(
    string Answer,
    PracticeDrillEvaluationView Evaluation);

public sealed record PrepBriefDrillInput(int? QuestionIndex);

public sealed record PracticeDrillView(
    Guid Id,
    string Status,
    Guid? SourceInterviewId,
    Guid? SourceTurnId,
    string SourceInterviewTitle,
    string CareerProfileKey,
    string CareerProfileDisplayName,
    int ProfileVersionNumber,
    string CompetencyKey,
    string CompetencyDisplayName,
    string Question,
    string QuestionType,
    string TargetLevel,
    string JudgedLevel,
    string? Answer,
    Guid? AnswerId,
    DateTimeOffset? AnsweredAt,
    DateTimeOffset? EvaluatedAt,
    PracticeDrillEvaluationView? Evaluation,
    PracticeDrillOriginalView? Original,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string SourceKind,
    Guid? SourcePrepBriefId,
    int? SourceQuestionIndex,
    Guid? SourceJobDescriptionId);

public static class PracticeDrillErrors
{
    public static readonly (int Status, string Code, string Detail) NotFound =
        (404, "PRACTICE_DRILL_NOT_FOUND", "Practice drill not found.");

    public static readonly (int Status, string Code, string Detail) SourceNotEligible =
        (409, "PRACTICE_DRILL_SOURCE_NOT_ELIGIBLE", "Only a graded question from an ended interview can be practised.");

    public static readonly (int Status, string Code, string Detail) AlreadyAnswered =
        (409, "PRACTICE_DRILL_ALREADY_ANSWERED", "This drill already has an answer.");

    public static readonly (int Status, string Code, string Detail) NotAnswered =
        (409, "PRACTICE_DRILL_NOT_ANSWERED", "Answer this question before evaluating.");
}
