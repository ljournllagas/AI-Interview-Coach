namespace InterviewCoach.Application.Progress;

public sealed record SkillAssessmentSnapshot(
    Guid Id,
    string Source,
    string Proficiency,
    string? Confidence,
    string? Evidence,
    string? Explanation,
    DateTimeOffset AssessedAt,
    DateTimeOffset CreatedAt,
    Guid? InterviewId,
    Guid? TurnId,
    string? CompetencyKey,
    bool Qualifying);

public sealed record SkillLevelResult(
    string? Proficiency,
    string? Source,
    string? Confidence,
    string? ManualExplanation);

public static class SkillProficiencyRules
{
    private static readonly string[] ProficiencyLabels =
        ["beginner", "basic", "intermediate", "advanced", "expert"];

    public static bool IsValidProficiency(string? value) =>
        value is not null && ProficiencyLabels.Contains(value, StringComparer.Ordinal);

    public static bool IsQualifying(SkillAssessmentSnapshot row) =>
        row.Source == "ai"
        && row.Qualifying
        && row.Confidence is ("medium" or "high");

    public static IReadOnlyList<SkillAssessmentSnapshot> NewestFirst(
        IEnumerable<SkillAssessmentSnapshot> rows) =>
        rows
            .OrderByDescending(row => row.AssessedAt)
            .ThenByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .ToList();

    public static SkillLevelResult Resolve(IReadOnlyList<SkillAssessmentSnapshot> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var ordered = NewestFirst(rows);
        var manual = ordered.FirstOrDefault(row => row.Source == "manual");
        if (manual is not null)
        {
            return new SkillLevelResult(manual.Proficiency, "manual", null, manual.Explanation);
        }

        var qualifying = ordered.Where(IsQualifying).ToList();
        if (qualifying.Count < 3)
        {
            return new SkillLevelResult(null, null, null, null);
        }

        var firstThree = qualifying.Take(3).ToList();
        var interviewCount = firstThree
            .Select(row => row.InterviewId)
            .Where(id => id is not null)
            .Distinct()
            .Count();
        if (interviewCount < 2)
        {
            return new SkillLevelResult(null, null, null, null);
        }

        var ranks = firstThree
            .Select(row => Rank(row.Proficiency))
            .Where(rank => rank is not null)
            .Select(rank => rank!.Value)
            .OrderBy(rank => rank)
            .ToList();
        if (ranks.Count != 3)
        {
            return new SkillLevelResult(null, null, null, null);
        }

        var confidence = firstThree.Any(row => row.Confidence == "medium") ? "medium" : "high";
        return new SkillLevelResult(Label(ranks[1]), "ai", confidence, null);
    }

    private static int? Rank(string? proficiency) => proficiency switch
    {
        "beginner" => 1,
        "basic" => 2,
        "intermediate" => 3,
        "advanced" => 4,
        "expert" => 5,
        _ => null,
    };

    private static string Label(int rank) => rank switch
    {
        1 => "beginner",
        2 => "basic",
        3 => "intermediate",
        4 => "advanced",
        5 => "expert",
        _ => throw new ArgumentOutOfRangeException(nameof(rank), rank, "Unknown proficiency rank."),
    };
}
