namespace InterviewCoach.Application.KnowledgeChecks;

/// <summary>The page that backs an answer, copied from the prep bank of the same Career Profile.</summary>
public sealed record BankSource(string Title, string Publisher, string Url);

public sealed record BankQuestion(
    string Id,
    string CompetencyKey,
    string Text,
    IReadOnlyList<string> Options,
    int CorrectIndex,
    string Explanation,
    BankSource Source);

/// <summary>All questions of one Knowledge Check. The review status is "draft" or "reviewed".</summary>
public sealed record KnowledgeBank(string ProfileKey, int Version, string ReviewStatus, IReadOnlyList<BankQuestion> Questions);
