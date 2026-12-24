namespace InterviewCoach.Application.Drills;

/// <summary>Interview Drill answer drafts follow the same limits as Prep Bank drafts.</summary>
public static class InterviewDrillDraftRules
{
    public const int MaxAnswerDraftLength = 2000;

    /// <summary>
    /// Trims the draft. Returns true with a null draft when it is empty (which clears it), and
    /// false when it is longer than <see cref="MaxAnswerDraftLength"/>.
    /// </summary>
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
