using InterviewCoach.Application.Study;

namespace InterviewCoach.Infrastructure.Study;

public sealed record NormalizedStudyLesson(
    string Title,
    string MissionTie,
    string OneWin,
    string BodyMarkdown,
    Guid PrimaryResourceId,
    IReadOnlyList<StudyCitation> Citations,
    string FollowUpReminder,
    IReadOnlyList<StoredStudyQuizQuestion> Quiz,
    IReadOnlyList<StoredStudyExplainBackPrompt> ExplainBack);

public sealed record NormalizedStudyReference(
    string Title,
    string BodyMarkdown,
    IReadOnlyList<StudyCitation> Citations);

public static class StudyValidation
{
    private const int MaxTitle = 200;
    private const int MaxMissionTie = 500;
    private const int MaxOneWin = 500;
    private const int MaxBody = 20000;
    private const int MaxFollowUp = 500;
    private const int MaxCitations = 8;
    private const int MaxQuiz = 4;
    private const int MaxQuizPrompt = 300;
    private const int MaxOption = 200;
    private const int MaxExplanation = 500;
    private const int MaxOptionExplanation = 300;
    private const int MinExplainBack = 1;
    private const int MaxExplainBack = 2;
    private const int MaxExplainBackPrompt = 400;
    private const int MaxExplainBackAnswer = 1200;
    private const int MinExplainBackKeyPoints = 2;
    private const int MaxExplainBackKeyPoints = 5;
    private const int MaxExplainBackKeyPoint = 200;

    public static NormalizedStudyLesson? NormalizeLesson(
        StudyLessonModel? model,
        IReadOnlyDictionary<string, StudyCitation> allowedSources,
        IReadOnlySet<Guid> resourceIds)
    {
        if (model is null)
        {
            return null;
        }

        var title = Required(model.Title, MaxTitle);
        var missionTie = Required(model.MissionTie, MaxMissionTie);
        var oneWin = Required(model.OneWin, MaxOneWin);
        var body = Required(model.BodyMarkdown, MaxBody);
        var followUp = Required(model.FollowUpReminder, MaxFollowUp);
        if (title is null || missionTie is null || oneWin is null || body is null || followUp is null)
        {
            return null;
        }

        if (!Guid.TryParse(model.PrimaryResourceId?.Trim(), out var primaryResourceId)
            || !resourceIds.Contains(primaryResourceId))
        {
            return null;
        }

        var citations = NormalizeCitations(model.Citations, allowedSources);
        if (citations is null)
        {
            return null;
        }

        var quiz = NormalizeQuiz(model.Quiz);
        if (quiz is null)
        {
            return null;
        }

        var explainBack = NormalizeExplainBack(model.ExplainBack, allowedSources);
        if (explainBack is null)
        {
            return null;
        }

        return new NormalizedStudyLesson(
            title,
            missionTie,
            oneWin,
            body,
            primaryResourceId,
            citations,
            followUp,
            quiz,
            explainBack);
    }

    public static NormalizedStudyReference? NormalizeReference(
        StudyReferenceModel? model,
        IReadOnlyDictionary<string, StudyCitation> allowedSources)
    {
        if (model is null)
        {
            return null;
        }

        var title = Required(model.Title, MaxTitle);
        var body = Required(model.BodyMarkdown, MaxBody);
        if (title is null || body is null)
        {
            return null;
        }

        var citations = NormalizeCitations(model.Citations, allowedSources);
        return citations is null ? null : new NormalizedStudyReference(title, body, citations);
    }

    private static IReadOnlyList<StudyCitation>? NormalizeCitations(
        IReadOnlyList<StudyCitationModel>? raw,
        IReadOnlyDictionary<string, StudyCitation> allowedSources)
    {
        if (raw is null)
        {
            return null;
        }

        var citations = OptionalCitations(raw, allowedSources);
        return citations.Count == 0 ? null : citations;
    }

    private static IReadOnlyList<StudyCitation> OptionalCitations(
        IReadOnlyList<StudyCitationModel>? raw,
        IReadOnlyDictionary<string, StudyCitation> allowedSources)
    {
        if (raw is null)
        {
            return [];
        }

        var citations = new List<StudyCitation>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in raw)
        {
            var sourceId = item?.SourceId?.Trim();
            if (string.IsNullOrEmpty(sourceId)
                || !allowedSources.TryGetValue(sourceId, out var source)
                || !seen.Add(sourceId))
            {
                continue;
            }

            citations.Add(source);
            if (citations.Count == MaxCitations)
            {
                break;
            }
        }

        return citations;
    }

    private static IReadOnlyList<StoredStudyExplainBackPrompt>? NormalizeExplainBack(
        IReadOnlyList<StudyExplainBackPromptModel>? raw,
        IReadOnlyDictionary<string, StudyCitation> allowedSources)
    {
        if (raw is null)
        {
            return null;
        }

        var normalized = new List<StoredStudyExplainBackPrompt>();
        foreach (var item in raw)
        {
            if (item is null)
            {
                continue;
            }

            var prompt = Required(item.Prompt, MaxExplainBackPrompt);
            var modelAnswer = Required(item.ModelAnswer, MaxExplainBackAnswer);
            if (prompt is null || modelAnswer is null || item.KeyPoints is null)
            {
                continue;
            }

            var keyPoints = new List<string>();
            var seenPoints = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var rawPoint in item.KeyPoints)
            {
                var keyPoint = PrepTruncate((rawPoint ?? string.Empty).Trim(), MaxExplainBackKeyPoint);
                if (keyPoint.Length == 0 || !seenPoints.Add(keyPoint))
                {
                    continue;
                }

                keyPoints.Add(keyPoint);
                if (keyPoints.Count == MaxExplainBackKeyPoints)
                {
                    break;
                }
            }

            if (keyPoints.Count < MinExplainBackKeyPoints)
            {
                continue;
            }

            var citations = OptionalCitations(item.Citations, allowedSources);
            normalized.Add(new StoredStudyExplainBackPrompt(
                $"e{normalized.Count + 1}",
                prompt,
                keyPoints,
                modelAnswer,
                citations));
            if (normalized.Count == MaxExplainBack)
            {
                break;
            }
        }

        return normalized.Count < MinExplainBack ? null : normalized;
    }

    private static IReadOnlyList<StoredStudyQuizQuestion>? NormalizeQuiz(
        IReadOnlyList<StudyQuizQuestionModel>? raw)
    {
        if (raw is null)
        {
            return null;
        }

        var normalized = new List<(string Prompt, List<string> Options, int CorrectIndex, string Explanation, List<string>? Rationales)>();
        foreach (var question in raw)
        {
            if (question is null)
            {
                continue;
            }

            var prompt = Required(question.Prompt, MaxQuizPrompt);
            var explanation = Required(question.Explanation, MaxExplanation);
            if (prompt is null
                || explanation is null
                || question.Options is null
                || question.CorrectOptionIndex is null)
            {
                continue;
            }

            var options = new List<string>();
            var seenOptions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var valid = true;
            foreach (var rawOption in question.Options)
            {
                var option = PrepTruncate((rawOption ?? string.Empty).Trim(), MaxOption);
                if (option.Length == 0 || !seenOptions.Add(option))
                {
                    valid = false;
                    break;
                }

                options.Add(option);
            }

            if (!valid
                || options.Count is < 3 or > 4
                || question.CorrectOptionIndex.Value < 0
                || question.CorrectOptionIndex.Value >= options.Count)
            {
                continue;
            }

            List<string>? rationales = null;
            if (question.OptionExplanations is not null
                && question.OptionExplanations.Count == options.Count
                && question.OptionExplanations.All(entry => !string.IsNullOrWhiteSpace(entry)))
            {
                rationales = question.OptionExplanations
                    .Select(entry => PrepTruncate(entry.Trim(), MaxOptionExplanation))
                    .ToList();
            }

            normalized.Add((prompt, options, question.CorrectOptionIndex.Value, explanation, rationales));
            if (normalized.Count == MaxQuiz)
            {
                break;
            }
        }

        if (normalized.Count < 2)
        {
            return null;
        }

        var result = new List<StoredStudyQuizQuestion>(normalized.Count);
        for (var index = 0; index < normalized.Count; index++)
        {
            var question = normalized[index];
            var desired = index % question.Options.Count;
            var delta = (question.CorrectIndex - desired + question.Options.Count) % question.Options.Count;
            var rotated = question.Options
                .Skip(delta)
                .Concat(question.Options.Take(delta))
                .ToList();
            var correctIndex = (question.CorrectIndex - delta + question.Options.Count) % question.Options.Count;
            var rotatedRationales = question.Rationales is null
                ? null
                : question.Rationales
                    .Skip(delta)
                    .Concat(question.Rationales.Take(delta))
                    .ToList();
            result.Add(new StoredStudyQuizQuestion(
                $"q{index + 1}",
                question.Prompt,
                rotated,
                correctIndex,
                question.Explanation,
                rotatedRationales));
        }

        return result;
    }

    private static string? Required(string? value, int limit)
    {
        var trimmed = (value ?? string.Empty).Trim();
        return trimmed.Length == 0 ? null : PrepTruncate(trimmed, limit);
    }

    private static string PrepTruncate(string value, int limit)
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
