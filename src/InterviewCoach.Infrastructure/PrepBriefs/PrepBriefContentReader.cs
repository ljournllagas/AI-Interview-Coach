using System.Text.Json;
using InterviewCoach.Application.PrepBriefs;

namespace InterviewCoach.Infrastructure.PrepBriefs;

public static class PrepBriefContentReader
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static bool TryReadQuestion(
        string? content,
        int index,
        out string question,
        out string kind)
    {
        question = string.Empty;
        kind = string.Empty;
        if (string.IsNullOrWhiteSpace(content) || index < 0)
        {
            return false;
        }

        PrepBriefContent? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<PrepBriefContent>(content, JsonOptions);
        }
        catch (JsonException)
        {
            return false;
        }

        if (parsed is null
            || parsed.LikelyQuestions is null
            || index >= parsed.LikelyQuestions.Count)
        {
            return false;
        }

        var entry = parsed.LikelyQuestions[index];
        if (entry is null)
        {
            return false;
        }

        var normalizedQuestion = (entry.Question ?? string.Empty).Trim();
        var normalizedKind = (entry.Kind ?? string.Empty).Trim().ToLowerInvariant();
        if (normalizedQuestion.Length == 0
            || (normalizedKind != "technical" && normalizedKind != "behavioral"))
        {
            return false;
        }

        question = normalizedQuestion;
        kind = normalizedKind;
        return true;
    }
}
