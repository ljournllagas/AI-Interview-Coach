namespace InterviewCoach.Application.PrepBank;

public sealed record PrepBankView(
    string ProfileKey,
    int ProfileVersion,
    IReadOnlyList<PrepBankItemView> Items);

public sealed record PrepBankItemView(
    string Id,
    string CompetencyKey,
    string CompetencyDisplayName,
    string Level,
    string Question,
    string ModelAnswer,
    string RubricSignal,
    PrepBankSourceView Source);

public sealed record PrepBankSourceView(string Title, string Publisher, string Url);
