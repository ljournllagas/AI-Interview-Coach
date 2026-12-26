namespace InterviewCoach.Application.Interviews;

public sealed record ScoreCheckInput(string? Reason);

public sealed record ScoreCheckSide(
    IReadOnlyList<EvaluationDimension> Dimensions,
    string[] Strengths,
    string[] Weaknesses,
    decimal? Overall);

public sealed record ScoreCheckView(
    Guid TurnId,
    string Reason,
    ScoreCheckSide First,
    ScoreCheckSide Second,
    string Agreement,
    DateTimeOffset CreatedAt,
    bool FirstCheckOutdated);

public static class ScoreCheckErrors
{
    public static readonly (int Status, string Code, string Detail) Unavailable =
        (409, "SCORE_CHECK_UNAVAILABLE", "You can check only a scored answer in a finished report.");
}
