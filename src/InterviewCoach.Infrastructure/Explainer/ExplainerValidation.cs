using InterviewCoach.Application.Explainer;

namespace InterviewCoach.Infrastructure.Explainer;

public static class ExplainerValidation
{
    public static NormalizedExplainer? Normalize(ExplainerModel? model, IReadOnlyList<ExplainerCitation> allowedCitations)
    {
        if (model is null)
        {
            return null;
        }

        var explanation = (model.Explanation ?? string.Empty).Trim();
        explanation = explanation.Replace("\r\n", "\n").Replace('\r', '\n');
        while (explanation.Contains("\n\n\n", StringComparison.Ordinal))
        {
            explanation = explanation.Replace("\n\n\n", "\n\n", StringComparison.Ordinal);
        }

        if (explanation.Length == 0 || explanation.Length > ExplainerRules.MaxExplanationCharacters)
        {
            return null;
        }

        if (model.Citations is null)
        {
            return null;
        }

        var allowedBySourceId = new Dictionary<string, ExplainerCitation>(StringComparer.Ordinal);
        foreach (var allowed in allowedCitations)
        {
            allowedBySourceId.TryAdd(allowed.SourceId, allowed);
        }

        var citations = new List<ExplainerCitation>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in model.Citations)
        {
            if (item is null)
            {
                continue;
            }

            var sourceId = item.SourceId?.Trim();
            if (string.IsNullOrEmpty(sourceId) || !allowedBySourceId.TryGetValue(sourceId, out var allowed))
            {
                continue;
            }

            if (!seen.Add(sourceId))
            {
                continue;
            }

            citations.Add(allowed);
            if (citations.Count == ExplainerRules.MaxCitations)
            {
                break;
            }
        }

        if (citations.Count == 0)
        {
            return null;
        }

        return new NormalizedExplainer(explanation, citations);
    }
}
