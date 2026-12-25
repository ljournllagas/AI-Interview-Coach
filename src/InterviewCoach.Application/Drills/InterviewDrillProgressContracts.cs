namespace InterviewCoach.Application.Drills;

public sealed record InterviewDrillProgressInput(string? Rating);

public sealed record InterviewDrillProgressView(
    string ProfileKey,
    string DrillId,
    string CompetencyKey,
    string Rating,
    DateTimeOffset UpdatedAt,
    // Set on save responses only; list responses leave it null.
    DateTimeOffset? NextReviewAt = null);

/// <summary>An empty or missing draft clears the saved draft for that drill.</summary>
public sealed record InterviewDrillDraftInput(string? AnswerDraft);

public sealed record InterviewDrillDraftView(
    string ProfileKey,
    string DrillId,
    string? AnswerDraft,
    DateTimeOffset? UpdatedAt);

public static class InterviewDrillProgressErrors
{
    public static readonly (int Status, string Code, string Detail) ProfileNotFound =
        (404, "CAREER_PROFILE_NOT_FOUND", "Career Profile not found.");
}
