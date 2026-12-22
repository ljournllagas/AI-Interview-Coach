using InterviewCoach.Domain.Glossary;

namespace InterviewCoach.Application.Glossary;

public static class GlossaryTermProgressRules
{
    public static readonly string[] AllowedRatings =
    [
        GlossaryTermRatings.NeedsPractice,
        GlossaryTermRatings.GotIt,
    ];

    public static bool TryNormalizeRating(string? raw, out string? normalized)
    {
        normalized = null;
        var trimmed = raw?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return true;
        }

        if (trimmed is GlossaryTermRatings.NeedsPractice or GlossaryTermRatings.GotIt)
        {
            normalized = trimmed;
            return true;
        }

        return false;
    }
}
