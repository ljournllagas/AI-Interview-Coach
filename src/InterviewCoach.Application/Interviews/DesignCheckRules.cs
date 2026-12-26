namespace InterviewCoach.Application.Interviews;

public static class DesignCheckRules
{
    private const string Missing = "missing";
    private const int MaxEvidence = 300;

    // One entry for each level item, in checklist order; an id that is not in the checklist is dropped (R20).
    public static IReadOnlyList<DesignCheckItemView> Normalize(
        DesignCheckModel model,
        IReadOnlyList<DesignChecklistItem> levelItems,
        IReadOnlySet<string> answeredStages)
    {
        var marks = (model.Items ?? [])
            .Where(item => item?.Id is not null)
            .GroupBy(item => item.Id!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        return levelItems
            .Select(item =>
            {
                var (status, evidence) = !answeredStages.Contains(item.Stage)
                    ? (Missing, "You ended before this stage.")
                    : marks.GetValueOrDefault(item.Id) is { Status: "met" or "partial" or Missing } mark
                        ? (mark.Status, Cut(mark.Evidence ?? string.Empty))
                        : (Missing, "Not checked");
                return new DesignCheckItemView(item.Id, item.Text, item.Stage, item.CompetencyKey, status, evidence);
            })
            .ToList();
    }

    // The evidence goes into jsonb, which refuses a NUL.
    private static string Cut(string evidence)
    {
        var text = evidence.Replace("\0", string.Empty, StringComparison.Ordinal);
        if (text.Length <= MaxEvidence)
        {
            return text;
        }

        return text[..(char.IsHighSurrogate(text[MaxEvidence - 1]) ? MaxEvidence - 1 : MaxEvidence)];
    }
}
