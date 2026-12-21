using InterviewCoach.Domain.PrepBank;

namespace InterviewCoach.Application.PrepBank;

public static class PrepBankProgressRules
{
    public const int MaxAnswerDraftLength = 2000;

    public static bool TryNormalizeRating(string? raw, out string? rating)
    {
        rating = null;
        var trimmed = raw?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return true;
        }

        if (!PrepBankRatings.IsValid(trimmed))
        {
            return false;
        }

        rating = trimmed;
        return true;
    }

    public static bool TryNormalizeAnswerDraft(string? raw, out string? draft)
    {
        draft = null;
        var trimmed = raw?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return true;
        }

        if (trimmed.Length > MaxAnswerDraftLength)
        {
            return false;
        }

        draft = trimmed;
        return true;
    }
}
