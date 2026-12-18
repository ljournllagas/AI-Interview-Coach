using InterviewCoach.Application.Coding;
using InterviewCoach.Application.Progress;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.UnitTests.CareerProfiles;

namespace InterviewCoach.UnitTests.Progress;

public sealed class LearningPlanRulesTests
{
    private static readonly DateTimeOffset Base = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ComputeMastery_with_no_evidence_is_not_started()
    {
        var result = LearningPlanRules.ComputeMastery([], Base);

        Assert.Equal("not_started", result.Mastery);
        Assert.Null(result.MasteryScore);
        Assert.Equal(0, result.EvidenceCount);
        Assert.Null(result.LastPracticedAt);
        Assert.Null(result.NextReviewAt);
        Assert.False(result.ReviewDue);
    }

    [Fact]
    public void ComputeMastery_with_single_high_evidence_is_developing_with_one_day_review()
    {
        var result = LearningPlanRules.ComputeMastery(
            [new("interview", 90, Base)],
            Base.AddHours(1));

        Assert.Equal("developing", result.Mastery);
        Assert.Equal(90, result.MasteryScore);
        Assert.Equal(1, result.EvidenceCount);
        Assert.Equal(Base.AddDays(1), result.NextReviewAt);
        Assert.False(result.ReviewDue);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(null)]
    public void ComputeMastery_with_low_or_null_average_below_two_evidence_uses_two_day_review(int? secondScore)
    {
        var result = LearningPlanRules.ComputeMastery(
            [new("interview", 65, Base), new("practice_drill", secondScore, Base.AddHours(2))],
            Base.AddDays(3));

        Assert.Equal("developing", result.Mastery);
        Assert.Equal(secondScore is null ? 65 : 63, result.MasteryScore);
        Assert.Equal(Base.AddHours(2).AddDays(2), result.NextReviewAt);
        Assert.True(result.ReviewDue);
    }

    [Fact]
    public void ComputeMastery_with_two_evidences_at_least_seventy_is_proficient_and_uses_seven_day_review()
    {
        var last = Base.AddHours(5);
        var result = LearningPlanRules.ComputeMastery(
            [new("interview", 72, Base), new("coding_lab", 68, last)],
            last.AddDays(7));

        Assert.Equal("proficient", result.Mastery);
        Assert.Equal(70, result.MasteryScore);
        Assert.Equal(last.AddDays(7), result.NextReviewAt);
        Assert.True(result.ReviewDue);

        var justBefore = LearningPlanRules.ComputeMastery(
            [new("interview", 72, Base), new("coding_lab", 68, last)],
            last.AddDays(7).AddTicks(-1));
        Assert.False(justBefore.ReviewDue);
    }

    [Fact]
    public void ComputeMastery_rounds_scores_away_from_zero_and_counts_sources()
    {
        var result = LearningPlanRules.ComputeMastery(
            [
                new("interview", 70, Base),
                new("practice_drill", 71, Base.AddHours(1)),
                new("coding_lab", null, Base.AddHours(2)),
            ],
            Base.AddHours(3));

        Assert.Equal(71, result.MasteryScore);
        Assert.Equal(3, result.EvidenceCount);
        Assert.Equal(1, result.InterviewEvidenceCount);
        Assert.Equal(1, result.DrillEvidenceCount);
        Assert.Equal(1, result.CodingEvidenceCount);
        Assert.Equal(Base.AddHours(2), result.LastPracticedAt);
    }

    [Theory]
    [InlineData(4, 4, "passed", 100)]
    [InlineData(2, 3, "failed", 67)]
    [InlineData(0, 4, "compile_error", 0)]
    [InlineData(0, 0, "passed", 100)]
    [InlineData(0, 0, "timeout", 0)]
    public void CodingScore_uses_pass_ratio_or_terminal_status(int passed, int total, string status, int expected)
    {
        Assert.Equal(expected, LearningPlanRules.CodingScore(passed, total, status));
    }

    [Fact]
    public void Rounding_helpers_use_away_from_zero()
    {
        Assert.Equal(71, LearningPlanRules.RoundScore(70.5m));
        Assert.Equal(69, LearningPlanRules.RoundScore(68.5m));
        Assert.Equal(0.123457m, LearningPlanRules.Round6(0.1234565m));
        Assert.Equal(0.123457m, LearningPlanRules.Round6(0.123456500m));
    }

    [Fact]
    public void RankSuggestions_orders_by_priority_coverage_sort_order_and_key()
    {
        var competencies = new[]
        {
            Competency("z.key", 0.2m, 1, ["s1"], 1),
            Competency("a.key", 0.2m, 1, ["s1"], 2),
            Competency("c.key", 0.2m, 2, ["s1"], 3),
            Competency("d.key", 0.3m, 3, ["s1"], 4),
        };

        var ranked = LearningPlanRules.RankSuggestions(
            competencies,
            new Dictionary<string, int> { ["s1"] = 3 },
            EmptyExcluded(),
            limit: 5);

        Assert.Equal(["d.key", "a.key", "z.key", "c.key"], ranked.Select(item => item.CompetencyKey).ToArray());
        Assert.All(ranked, item => Assert.Equal(1, item.AssessedSkillCount));
        Assert.All(ranked, item => Assert.Equal(1, item.SkillCount));
        Assert.Equal(0.12m, ranked[0].Priority);
    }

    [Fact]
    public void RankSuggestions_excludes_keys_and_omits_zero_priority_or_zero_skill_competencies()
    {
        var competencies = new[]
        {
            Competency("excluded.key", 0.5m, 1, ["s1"], 2),
            Competency("expert.key", 0.4m, 2, ["s1"], 1),
            Competency("no-skill.key", 0.4m, 3, [], 1),
            Competency("kept.key", 0.3m, 4, ["s1"], 1),
        };

        var ranked = LearningPlanRules.RankSuggestions(
            competencies,
            new Dictionary<string, int> { ["s1"] = 5 },
            new HashSet<string>(StringComparer.Ordinal) { "excluded.key" });

        // All skills expert => zero priority; no suggestions.
        Assert.Empty(ranked);

        var mixed = LearningPlanRules.RankSuggestions(
            [Competency("excluded.key", 0.5m, 1, ["s1"], 2), Competency("kept.key", 0.3m, 4, ["s1", "s2"], 1)],
            new Dictionary<string, int>(StringComparer.Ordinal) { ["s1"] = 5, ["s2"] = 3 },
            new HashSet<string>(StringComparer.Ordinal) { "excluded.key" });

        var single = Assert.Single(mixed);
        Assert.Equal("kept.key", single.CompetencyKey);
        Assert.Equal(2, single.AssessedSkillCount);
        Assert.Equal(2, single.SkillCount);
        Assert.Equal(0.06m, single.Priority);
    }

    [Fact]
    public void All_catalog_challenges_map_to_existing_current_profile_competencies()
    {
        var content = CareerProfileContentLoader.Load(RepoPaths.CareerProfileContent);

        foreach (var challenge in CodingChallengeCatalog.Challenges)
        {
            var competencyKey = LearningPlanRules.CompetencyForChallenge(
                challenge.CareerProfileKey,
                challenge.Key);
            Assert.False(string.IsNullOrWhiteSpace(competencyKey), $"{challenge.CareerProfileKey}/{challenge.Key}");
            var current = content.Files
                .Where(file => file.Content.ProfileKey == challenge.CareerProfileKey)
                .MaxBy(file => file.Content.Version)!.Content;
            Assert.Contains(current.Competencies, competency => competency.Key == competencyKey);
        }

        Assert.Null(LearningPlanRules.CompetencyForChallenge("unknown", "distinct-in-order"));
        Assert.Null(LearningPlanRules.CompetencyForChallenge("ai-engineer", "distinct-in-order"));
    }

    private static LearningPlanCompetencySource Competency(
        string key,
        decimal coverageWeight,
        int sortOrder,
        IReadOnlyList<string> skills,
        int displayIndex) =>
        new(key, $"Competency {displayIndex}", "Category", coverageWeight, sortOrder, skills);

    private static IReadOnlySet<string> EmptyExcluded() =>
        new HashSet<string>(StringComparer.Ordinal);
}
