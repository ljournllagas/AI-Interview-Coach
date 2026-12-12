namespace InterviewCoach.Infrastructure.Interviews;

// The plain-string response shape; InterviewTurnService owns the length/type checks (R7).
public sealed record TurnModel(string Question, bool IsFollowUp, string QuestionType);
