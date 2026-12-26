namespace InterviewCoach.Application.Progress;

public sealed record JobInterviewInput(
    Guid? JobDescriptionId,
    string? CareerProfileKey,
    string? TargetLevel,
    string? Label,
    string? RoundType,
    DateOnly? InterviewDate,
    int? HoursPerWeek,
    string? Status);

public sealed record JobInterviewView(
    Guid Id,
    Guid? JobDescriptionId,
    string? JobTitle,
    bool JobArchived,
    string CareerProfileKey,
    string CareerProfileName,
    string TargetLevel,
    string Label,
    string RoundType,
    DateOnly InterviewDate,
    int HoursPerWeek,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? RecordedAt);

public sealed record RecordQuestionInput(
    Guid? Id,
    string? Question,
    string? MyAnswer,
    string? SelfRating,
    string? CompetencyKey,
    string? QuestionType);

public sealed record JobInterviewRecordInput(
    string? Result,
    string? Notes,
    DateTimeOffset? RecordedAt,
    IReadOnlyList<RecordQuestionInput>? Questions);

public sealed record RecordQuestionView(
    Guid Id,
    string Question,
    string? MyAnswer,
    string? SelfRating,
    string? CompetencyKey,
    string QuestionType,
    bool HasPracticeDrill);

public sealed record JobInterviewRecordView(
    Guid Id,
    Guid? JobDescriptionId,
    string Label,
    string CareerProfileKey,
    string TargetLevel,
    DateOnly InterviewDate,
    string Status,
    string? Result,
    string? Notes,
    DateTimeOffset? RecordedAt,
    IReadOnlyList<RecordQuestionView> Questions);

public sealed record PastWeek(DateOnly WeekStart, int ActivityTotal, int InterviewsEnded);

public sealed record JobInterviewPlanView(
    JobInterviewView Interview,
    DateOnly Today,
    bool ProfileActive,
    bool ProfileSelected,
    InterviewPlanResult Plan,
    IReadOnlyList<PastWeek> PastWeeks);
