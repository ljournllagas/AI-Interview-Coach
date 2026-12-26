namespace InterviewCoach.Application.Interviews;

public sealed record AnswerInput(string? AnswerId, string? Text, DesignBoardInput? Board = null);

public sealed record TranscriptView(InterviewDetail Interview, IReadOnlyList<TurnView> Turns);

public sealed record OpeningTurnDraft(string Question, string CompetencyKey, bool IsFollowUp, string QuestionType,
    string? DesignStage = null);
