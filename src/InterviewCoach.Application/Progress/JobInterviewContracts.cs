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
    DateTimeOffset UpdatedAt);

public sealed record PastWeek(DateOnly WeekStart, int ActivityTotal, int InterviewsEnded);

public sealed record JobInterviewPlanView(
    JobInterviewView Interview,
    DateOnly Today,
    bool ProfileActive,
    bool ProfileSelected,
    InterviewPlanResult Plan,
    IReadOnlyList<PastWeek> PastWeeks);
