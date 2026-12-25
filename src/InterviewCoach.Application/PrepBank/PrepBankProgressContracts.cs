namespace InterviewCoach.Application.PrepBank;

// Rated: the learner rated just now, so an unchanged rating restarts its review date. Draft and bookmark saves omit it.
public sealed record PrepBankProgressInput(string? Rating, string? AnswerDraft, bool? Saved, bool? Rated = null);

public sealed record PrepBankProgressView(
    string ProfileKey,
    int ProfileVersion,
    string QuestionId,
    string CompetencyKey,
    string? Rating,
    string? AnswerDraft,
    bool Saved,
    DateTimeOffset UpdatedAt,
    // Set on save responses only; list responses leave it null.
    DateTimeOffset? NextReviewAt = null);
