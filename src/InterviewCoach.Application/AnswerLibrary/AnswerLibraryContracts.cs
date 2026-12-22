namespace InterviewCoach.Application.AnswerLibrary;

public sealed record AnswerLibraryCounts(
    int PrepBank,
    int PracticeDrill,
    int Interview,
    int CodingAttempt,
    int AnswerCoach,
    int Total);

public sealed record AnswerLibraryView(
    AnswerLibraryCounts Counts,
    IReadOnlyList<AnswerLibraryPrepBankItemView> PrepBank,
    IReadOnlyList<AnswerLibraryPracticeDrillItemView> PracticeDrills,
    IReadOnlyList<AnswerLibraryInterviewAnswerView> InterviewAnswers,
    IReadOnlyList<AnswerLibraryCodingAttemptView> CodingAttempts,
    IReadOnlyList<AnswerLibraryAnswerCoachView> AnswerCoach);

public sealed record AnswerLibraryPrepBankItemView(
    string ProfileKey,
    string ProfileDisplayName,
    string CompetencyKey,
    string CompetencyDisplayName,
    string QuestionId,
    string Question,
    string AnswerDraft,
    string? Rating,
    bool Saved,
    DateTimeOffset UpdatedAt,
    string DeepLink);

public sealed record AnswerLibraryPracticeDrillItemView(
    Guid DrillId,
    string SourceKind,
    Guid? SourceInterviewId,
    Guid? SourcePrepBriefId,
    string ProfileKey,
    string ProfileDisplayName,
    string CompetencyKey,
    string CompetencyDisplayName,
    string Question,
    string Answer,
    string? OriginalAnswer,
    string? ImprovedAnswer,
    string Status,
    DateTimeOffset UpdatedAt,
    string DeepLink,
    string? SourceDeepLink);

public sealed record AnswerLibraryInterviewAnswerView(
    Guid InterviewId,
    Guid TurnId,
    int Sequence,
    string InterviewStatus,
    string ProfileKey,
    string ProfileDisplayName,
    string CompetencyKey,
    string CompetencyDisplayName,
    string Question,
    string Answer,
    DateTimeOffset AnsweredAt,
    string DeepLink);

public sealed record AnswerLibraryCodingAttemptView(
    Guid AttemptId,
    string ChallengeKey,
    string ChallengeTitle,
    string Language,
    string ProfileKey,
    string ProfileDisplayName,
    string Status,
    int PassedTests,
    int TotalTests,
    DateTimeOffset CreatedAt,
    string DeepLink);

public sealed record AnswerLibraryAnswerCoachView(
    Guid Id,
    string Source,
    string ProfileKey,
    string ProfileDisplayName,
    string SourceItemId,
    string CompetencyKey,
    string CompetencyDisplayName,
    string Question,
    string Answer,
    string ImprovedAnswer,
    DateTimeOffset EvaluatedAt,
    string DeepLink);
