namespace InterviewCoach.Application.KnowledgeChecks;

public sealed record OpenAttemptSummary(Guid Id, int Answered);

public sealed record SubmittedAttemptSummary(Guid Id, int CorrectCount, bool Passed, DateTimeOffset SubmittedAt);

/// <summary>The state is "created", "passed", "in_progress", "waiting" or "not_started".</summary>
public sealed record KnowledgeCheckStatusView(
    bool Offered,
    string State,
    OpenAttemptSummary? OpenAttempt,
    SubmittedAttemptSummary? LastAttempt,
    DateTimeOffset? NextAttemptAt);

// No correct option and no explanation: a learner reads this while the attempt is open.
public sealed record KnowledgeCheckQuestionView(string Id, string CompetencyName, string Text, IReadOnlyList<string> Options);

public sealed record CompetencyResultView(string Key, string Name, int Correct, int Total, bool InLatestProfile);

public sealed record KnowledgeCheckResultView(
    int CorrectCount,
    int QuestionCount,
    bool Passed,
    IReadOnlyList<CompetencyResultView> Competencies,
    IReadOnlyList<WrongAnswer> Wrong);

public sealed record KnowledgeCheckAttemptView(
    Guid Id,
    string CareerProfileKey,
    string ProfileName,
    bool Offered,
    DateTimeOffset? SubmittedAt,
    IReadOnlyList<KnowledgeCheckQuestionView> Questions,
    IReadOnlyDictionary<string, int> Answers,
    KnowledgeCheckResultView? Result);

/// <summary>A start gives an attempt, or the time from which the learner can try again.</summary>
public sealed record KnowledgeCheckStart(KnowledgeCheckAttemptView? Attempt, bool IsNew, DateTimeOffset? NextAttemptAt);

public sealed record KnowledgeAnswerInput(int? Option);

public sealed record KnowledgeSubmitAnswer(string? QuestionId, int? Option);

public sealed record KnowledgeSubmitInput(IReadOnlyList<KnowledgeSubmitAnswer?>? Answers);

public static class KnowledgeCheckErrors
{
    public static readonly (int Status, string Code, string Detail) NotFound =
        (404, "KNOWLEDGE_CHECK_NOT_FOUND", "Attempt not found.");

    public static readonly (int Status, string Code, string Detail) ProfileNotFound =
        (404, "CAREER_PROFILE_NOT_FOUND", "Career Profile not found.");

    public static readonly (int Status, string Code, string Detail) NotOffered =
        (409, "KNOWLEDGE_CHECK_NOT_OFFERED", "The Knowledge Check is not offered now.");

    public static readonly (int Status, string Code, string Detail) Passed =
        (409, "KNOWLEDGE_CHECK_PASSED", "You already passed this Knowledge Check.");

    public static readonly (int Status, string Code, string Detail) Wait =
        (409, "KNOWLEDGE_CHECK_WAIT", "You can try again 24 hours after your last try.");

    public static readonly (int Status, string Code, string Detail) Submitted =
        (409, "KNOWLEDGE_CHECK_SUBMITTED", "This attempt is already submitted.");

    public static readonly (int Status, string Code, string Detail) Incomplete =
        (409, "KNOWLEDGE_CHECK_INCOMPLETE", "Answer every question before you submit.");
}
