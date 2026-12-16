using InterviewCoach.Application.PrepBriefs;

namespace InterviewCoach.Infrastructure.PrepBriefs;

public static class PrepBriefValidation
{
    private const int MaxSummary = 1000;
    private const int MaxRequirements = 15;
    private const int MaxRequirementCharacters = 300;
    private const int MaxEvidenceCharacters = 500;
    private const int MaxRequirementActionCharacters = 400;
    private const int MaxGaps = 5;
    private const int MaxGapTitleCharacters = 200;
    private const int MaxGapWhyCharacters = 500;
    private const int MaxGapActionCharacters = 400;
    private const int MaxQuestions = 10;
    private const int MaxQuestionCharacters = 300;
    private const int MaxFocusCharacters = 120;
    private const int MaxStudyActions = 8;
    private const int MaxStudyActionCharacters = 300;

    private static readonly HashSet<string> Importances =
        ["required", "nice_to_have", "responsibility"];
    private static readonly HashSet<string> Statuses = ["strong", "partial", "gap"];
    private static readonly HashSet<string> Priorities = ["high", "medium", "low"];
    private static readonly HashSet<string> Kinds = ["technical", "behavioral"];

    public static PrepBriefContent? Normalize(PrepBriefModel? model)
    {
        if (model is null)
        {
            return null;
        }

        var summary = Truncate((model.Summary ?? string.Empty).Trim(), MaxSummary);
        if (summary.Length == 0)
        {
            return null;
        }

        var requirements = new List<PrepRequirementView>();
        foreach (var item in model.Requirements ?? [])
        {
            var normalized = NormalizeRequirement(item);
            if (normalized is not null)
            {
                requirements.Add(normalized);
                if (requirements.Count == MaxRequirements)
                {
                    break;
                }
            }
        }

        if (requirements.Count == 0)
        {
            return null;
        }

        var gaps = new List<PrepGapView>();
        var seenGaps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in model.Gaps ?? [])
        {
            var normalized = NormalizeGap(item);
            if (normalized is not null && seenGaps.Add(normalized.Title))
            {
                gaps.Add(normalized);
                if (gaps.Count == MaxGaps)
                {
                    break;
                }
            }
        }

        var questions = new List<PrepQuestionView>();
        foreach (var item in model.LikelyQuestions ?? [])
        {
            var normalized = NormalizeQuestion(item);
            if (normalized is not null)
            {
                questions.Add(normalized);
                if (questions.Count == MaxQuestions)
                {
                    break;
                }
            }
        }

        if (questions.Count == 0)
        {
            return null;
        }

        var actions = new List<string>();
        var seenActions = new HashSet<string>(StringComparer.Ordinal);
        foreach (var value in model.StudyActions ?? [])
        {
            var action = Truncate((value ?? string.Empty).Trim(), MaxStudyActionCharacters);
            if (action.Length > 0 && seenActions.Add(action))
            {
                actions.Add(action);
                if (actions.Count == MaxStudyActions)
                {
                    break;
                }
            }
        }

        if (actions.Count == 0)
        {
            return null;
        }

        return new PrepBriefContent(summary, requirements, gaps, questions, actions);
    }

    private static PrepRequirementView? NormalizeRequirement(PrepRequirementModel? item)
    {
        if (item is null)
        {
            return null;
        }

        var requirement = Truncate((item.Requirement ?? string.Empty).Trim(), MaxRequirementCharacters);
        var importance = Enum(item.Importance);
        var status = Enum(item.Status);
        var action = Truncate((item.Action ?? string.Empty).Trim(), MaxRequirementActionCharacters);
        if (requirement.Length == 0
            || action.Length == 0
            || !Importances.Contains(importance)
            || !Statuses.Contains(status))
        {
            return null;
        }

        var resumeEvidence = Truncate((item.ResumeEvidence ?? string.Empty).Trim(), MaxEvidenceCharacters);
        var interviewEvidence = Truncate((item.InterviewEvidence ?? string.Empty).Trim(), MaxEvidenceCharacters);
        return new PrepRequirementView(
            requirement,
            importance,
            status,
            resumeEvidence.Length == 0 ? "No resume evidence." : resumeEvidence,
            interviewEvidence.Length == 0 ? "No interview evidence yet." : interviewEvidence,
            action);
    }

    private static PrepGapView? NormalizeGap(PrepGapModel? item)
    {
        if (item is null)
        {
            return null;
        }

        var title = Truncate((item.Title ?? string.Empty).Trim(), MaxGapTitleCharacters);
        var priority = Enum(item.Priority);
        var action = Truncate((item.Action ?? string.Empty).Trim(), MaxGapActionCharacters);
        if (title.Length == 0 || action.Length == 0 || !Priorities.Contains(priority))
        {
            return null;
        }

        return new PrepGapView(
            title,
            priority,
            Truncate((item.Why ?? string.Empty).Trim(), MaxGapWhyCharacters),
            action);
    }

    private static PrepQuestionView? NormalizeQuestion(PrepQuestionModel? item)
    {
        if (item is null)
        {
            return null;
        }

        var question = Truncate((item.Question ?? string.Empty).Trim(), MaxQuestionCharacters);
        var kind = Enum(item.Kind);
        if (question.Length == 0 || !Kinds.Contains(kind))
        {
            return null;
        }

        var focus = Truncate((item.Focus ?? string.Empty).Trim(), MaxFocusCharacters);
        return new PrepQuestionView(question, kind, focus.Length == 0 ? "General" : focus);
    }

    private static string Enum(string? value) =>
        (value ?? string.Empty).Trim().ToLowerInvariant();

    private static string Truncate(string value, int limit)
    {
        if (value.Length <= limit)
        {
            return value;
        }

        var length = Math.Max(0, limit - 1);
        if (length > 0 && char.IsHighSurrogate(value[length - 1]))
        {
            length--;
        }

        return value[..length] + ".";
    }
}
