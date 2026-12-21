namespace InterviewCoach.Application.PrepBank;

public sealed record PrepBankProgressInput(string? Rating, string? AnswerDraft, bool? Saved);

public sealed record PrepBankProgressView(
    string ProfileKey,
    int ProfileVersion,
    string QuestionId,
    string CompetencyKey,
    string? Rating,
    string? AnswerDraft,
    bool Saved,
    DateTimeOffset UpdatedAt);
