namespace InterviewCoach.Application.Study;

public sealed record StudyWorkspaceInput(
    string? Topic,
    string? MissionMarkdown,
    string? NotesMarkdown,
    string? CareerProfileKey,
    string? CompetencyKey);

public sealed record StudyWorkspaceUpdateInput(
    string? Topic,
    string? MissionMarkdown,
    string? NotesMarkdown);

public sealed record StudyLessonGenerationOptionsInput(string? Style, string? Focus);

public static class StudyLessonStyleOptions
{
    public static readonly IReadOnlyList<string> AllowedValues = ["simpler", "deeper", "more-examples", "shorter"];

    public const int MaxFocusCharacters = 200;

    public static bool IsValid(string? style) =>
        style is not null && AllowedValues.Contains(style, StringComparer.Ordinal);
}

public sealed record StudyResourceInput(
    string? Kind,
    string? Title,
    string? Url,
    string? Notes);

public sealed record StudyLearningRecordInput(string? Title, string? BodyMarkdown);

public sealed record StudyQuizAnswerInput(string? QuestionId, int? SelectedOptionIndex);

public sealed record StudyQuizAttemptInput(IReadOnlyList<StudyQuizAnswerInput>? Answers);

public sealed record StudyExplainBackAttemptInput(
    string? PromptId,
    string? Explanation,
    IReadOnlyList<int>? CheckedKeyPointIndexes);

public sealed record StudyExplainBackAttemptView(
    Guid Id,
    string PromptId,
    string Explanation,
    IReadOnlyList<int> CheckedKeyPointIndexes,
    int CheckedCount,
    int KeyPointCount,
    DateTimeOffset CreatedAt);

public sealed record StudyCitation(string Kind, string SourceId, string Label);

public sealed record StoredStudyQuizQuestion(
    string Id,
    string Prompt,
    IReadOnlyList<string> Options,
    int CorrectOptionIndex,
    string Explanation,
    IReadOnlyList<string>? OptionExplanations = null);

public sealed record StoredStudyExplainBackPrompt(
    string Id,
    string Prompt,
    IReadOnlyList<string> KeyPoints,
    string ModelAnswer,
    IReadOnlyList<StudyCitation> Citations);

public sealed record StudyExplainBackPromptView(
    string Id,
    string Prompt,
    IReadOnlyList<string> KeyPoints,
    string ModelAnswer,
    IReadOnlyList<StudyCitation> Citations);

public sealed record StudyExplainBackPromptModel(
    string? Prompt,
    IReadOnlyList<string>? KeyPoints,
    string? ModelAnswer,
    IReadOnlyList<StudyCitationModel>? Citations);

public sealed record StudyWorkspaceSummaryView(
    Guid Id,
    string Topic,
    string? CareerProfileKey,
    string? CareerProfileDisplayName,
    string? CompetencyKey,
    int ResourceCount,
    int LessonCount,
    int ReferenceDocCount,
    int LearningRecordCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record StudyWorkspaceView(
    Guid Id,
    string Topic,
    string MissionMarkdown,
    string NotesMarkdown,
    string? CareerProfileKey,
    string? CareerProfileDisplayName,
    string? CompetencyKey,
    string? CompetencyDisplayName,
    IReadOnlyList<StudyResourceView> Resources,
    IReadOnlyList<StudyLessonView> Lessons,
    IReadOnlyList<StudyReferenceDocView> ReferenceDocs,
    IReadOnlyList<StudyLearningRecordView> LearningRecords,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record StudyResourceView(
    Guid Id,
    string Kind,
    string Title,
    string? Url,
    string Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record StudyQuizQuestionView(
    string Id,
    string Prompt,
    IReadOnlyList<string> Options);

public sealed record StudyAttemptSummaryView(
    Guid Id,
    int CorrectCount,
    int TotalCount,
    DateTimeOffset CreatedAt,
    IReadOnlyList<string> MissedQuestionIds);

public sealed record StudyLessonView(
    Guid Id,
    Guid StudyWorkspaceId,
    int LessonNumber,
    string Title,
    string MissionTie,
    string OneWin,
    string BodyMarkdown,
    Guid? PrimaryResourceId,
    string? PrimaryResourceTitle,
    IReadOnlyList<StudyCitation> Citations,
    string FollowUpReminder,
    IReadOnlyList<StudyQuizQuestionView> Quiz,
    IReadOnlyList<StudyExplainBackPromptView> ExplainBack,
    DateTimeOffset? CompletedAt,
    int AttemptCount,
    StudyAttemptSummaryView? LatestAttempt,
    string PromptVersion,
    string ModelId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record StudyReferenceDocView(
    Guid Id,
    Guid StudyWorkspaceId,
    string Title,
    string BodyMarkdown,
    IReadOnlyList<StudyCitation> Citations,
    string PromptVersion,
    string ModelId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record StudyLearningRecordView(
    Guid Id,
    Guid StudyWorkspaceId,
    string Title,
    string BodyMarkdown,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record StudyQuizAnswerResultView(
    string QuestionId,
    int SelectedOptionIndex,
    int CorrectOptionIndex,
    bool Correct,
    string Explanation,
    string? SelectedOptionExplanation = null,
    string? CorrectOptionExplanation = null);

public sealed record StudyQuizAttemptView(
    Guid Id,
    Guid StudyLessonId,
    int CorrectCount,
    int TotalCount,
    IReadOnlyList<StudyQuizAnswerResultView> Results,
    IReadOnlyList<string> MissedQuestionIds,
    DateTimeOffset CreatedAt);

public sealed record StudyLessonModel(
    string? Title,
    string? MissionTie,
    string? OneWin,
    string? BodyMarkdown,
    string? PrimaryResourceId,
    IReadOnlyList<StudyCitationModel>? Citations,
    string? FollowUpReminder,
    IReadOnlyList<StudyQuizQuestionModel>? Quiz,
    IReadOnlyList<StudyExplainBackPromptModel>? ExplainBack = null);

public sealed record StudyCitationModel(string? SourceId);

public sealed record StudyQuizQuestionModel(
    string? Prompt,
    IReadOnlyList<string>? Options,
    int? CorrectOptionIndex,
    string? Explanation,
    IReadOnlyList<string>? OptionExplanations = null);

public sealed record StudyReferenceModel(
    string? Title,
    string? BodyMarkdown,
    IReadOnlyList<StudyCitationModel>? Citations);

public static class StudyErrors
{
    public static readonly (int Status, string Code, string Detail) WorkspaceNotFound =
        (404, "STUDY_WORKSPACE_NOT_FOUND", "Study workspace not found.");

    public static readonly (int Status, string Code, string Detail) ResourceNotFound =
        (404, "STUDY_RESOURCE_NOT_FOUND", "Study resource not found.");

    public static readonly (int Status, string Code, string Detail) LessonNotFound =
        (404, "STUDY_LESSON_NOT_FOUND", "Study lesson not found.");

    public static readonly (int Status, string Code, string Detail) ReferenceDocNotFound =
        (404, "STUDY_REFERENCE_DOC_NOT_FOUND", "Study reference not found.");

    public static readonly (int Status, string Code, string Detail) LearningRecordNotFound =
        (404, "STUDY_LEARNING_RECORD_NOT_FOUND", "Study learning record not found.");

    public static readonly (int Status, string Code, string Detail) QuizAttemptNotFound =
        (404, "STUDY_QUIZ_ATTEMPT_NOT_FOUND", "Study quiz attempt not found.");

    public static readonly (int Status, string Code, string Detail) ResourcesRequired =
        (409, "STUDY_RESOURCES_REQUIRED", "Add at least one resource before generating a lesson.");

    public static readonly (int Status, string Code, string Detail) ReferenceResourcesRequired =
        (409, "STUDY_RESOURCES_REQUIRED", "Add at least one resource before generating a reference.");

    public static readonly (int Status, string Code, string Detail) AiOutputInvalid =
        (502, "AI_OUTPUT_INVALID", "The AI provider returned output that could not be used.");
}
