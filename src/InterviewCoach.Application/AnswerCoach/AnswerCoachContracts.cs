using InterviewCoach.Application.Interviews;

namespace InterviewCoach.Application.AnswerCoach;

public static class AnswerCoachSources
{
    public const string PrepBank = "prep_bank";

    public const string InterviewDrill = "interview_drill";

    public static readonly string[] All = [PrepBank, InterviewDrill];
}

public sealed record AnswerCoachAnswerInput(string? AnswerId, string? Answer);

public sealed record InterviewDrillAnswerCoachInput(string? AnswerId, string? Answer, string? Question);

public sealed record AnswerCoachFeedbackView(
    IReadOnlyList<EvaluationDimension> Dimensions,
    string[] Strengths,
    string[] Weaknesses,
    string ImprovedAnswer);

public sealed record AnswerCoachEvaluationView(
    Guid Id,
    string Source,
    string ProfileKey,
    int ProfileVersion,
    string SourceItemId,
    string CompetencyKey,
    string CompetencyDisplayName,
    string Question,
    string TargetLevel,
    string JudgedLevel,
    string Answer,
    Guid AnswerId,
    DateTimeOffset EvaluatedAt,
    DateTimeOffset UpdatedAt,
    AnswerCoachFeedbackView Feedback);

public static class AnswerCoachErrors
{
    public static readonly (int Status, string Code, string Detail) CareerProfileNotFound =
        (404, "CAREER_PROFILE_NOT_FOUND", "Career Profile not found.");
}
