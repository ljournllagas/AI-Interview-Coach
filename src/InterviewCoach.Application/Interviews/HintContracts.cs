namespace InterviewCoach.Application.Interviews;

public sealed record HintInput(string? HintId);

public sealed record TurnHintView(
    Guid Id,
    Guid HintId,
    int Level,
    string Text,
    DateTimeOffset CreatedAt);
