namespace InterviewCoach.Application.AnswerCoach;

public static class AnswerCoachRules
{
    public const int MaxAnswerLength = 2000;

    public const int MaxQuestionLength = 2000;

    public static bool TryNormalizeAnswer(string? raw, out string answer)
    {
        answer = raw?.Trim() ?? string.Empty;
        if (answer.Length == 0 || answer.Length > MaxAnswerLength)
        {
            answer = string.Empty;
            return false;
        }

        return true;
    }

    public static bool TryNormalizeQuestion(string? raw, out string question)
    {
        question = raw?.Trim() ?? string.Empty;
        if (question.Length == 0 || question.Length > MaxQuestionLength)
        {
            question = string.Empty;
            return false;
        }

        return true;
    }
}
