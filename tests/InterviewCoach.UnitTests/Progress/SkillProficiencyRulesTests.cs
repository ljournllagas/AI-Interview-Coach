using InterviewCoach.Application.Progress;

namespace InterviewCoach.UnitTests.Progress;

public sealed class SkillProficiencyRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Fewer_than_three_qualifying_rows_is_null()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        Assert.Null(SkillProficiencyRules.Resolve([]).Proficiency);
        Assert.Null(SkillProficiencyRules.Resolve([Ai(proficiency: "advanced", at: Now, interview: first)]).Proficiency);
        var two = SkillProficiencyRules.Resolve(
        [
            Ai(proficiency: "advanced", at: Now, interview: first),
            Ai(proficiency: "expert", at: Now.AddMinutes(1), interview: second),
        ]);
        Assert.Null(two.Proficiency);
        Assert.Null(two.Source);
        Assert.Null(two.Confidence);
    }

    [Fact]
    public void Three_qualifying_rows_from_one_interview_is_null()
    {
        var interview = Guid.NewGuid();

        var result = SkillProficiencyRules.Resolve(
        [
            Ai(proficiency: "advanced", at: Now, interview: interview),
            Ai(proficiency: "expert", at: Now.AddMinutes(1), interview: interview),
            Ai(proficiency: "expert", at: Now.AddMinutes(2), interview: interview),
        ]);

        Assert.Null(result.Proficiency);
    }

    [Fact]
    public void Takes_the_median_of_the_newest_three_qualifying_rows()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        var result = SkillProficiencyRules.Resolve(
        [
            Ai(proficiency: "beginner", confidence: "high", at: Now, interview: first),
            Ai(proficiency: "expert", confidence: "medium", at: Now.AddMinutes(1), interview: first),
            Ai(proficiency: "intermediate", confidence: "high", at: Now.AddMinutes(2), interview: second),
        ]);

        Assert.Equal("intermediate", result.Proficiency);
        Assert.Equal("ai", result.Source);
        Assert.Equal("medium", result.Confidence);
        Assert.Null(result.ManualExplanation);
    }

    [Fact]
    public void Uses_only_the_newest_three_qualifying_rows()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        var result = SkillProficiencyRules.Resolve(
        [
            Ai(proficiency: "beginner", confidence: "high", at: Now, interview: first),
            Ai(proficiency: "expert", confidence: "high", at: Now.AddMinutes(1), interview: first),
            Ai(proficiency: "expert", confidence: "high", at: Now.AddMinutes(2), interview: second),
            Ai(proficiency: "expert", confidence: "high", at: Now.AddMinutes(3), interview: second),
        ]);

        Assert.Equal("expert", result.Proficiency);
        Assert.Equal("high", result.Confidence);
    }

    [Fact]
    public void Low_confidence_learning_and_non_ai_rows_do_not_qualify()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        var result = SkillProficiencyRules.Resolve(
        [
            Ai(proficiency: "beginner", confidence: "high", at: Now, interview: first),
            Ai(proficiency: "expert", confidence: "high", at: Now.AddMinutes(1), interview: second),
            Ai(proficiency: "expert", confidence: "low", at: Now.AddMinutes(2), interview: second),
            Ai(proficiency: "expert", confidence: "high", at: Now.AddMinutes(3), interview: second, qualifying: false),
        ]);

        Assert.Null(result.Proficiency);
    }

    [Fact]
    public void High_confidence_when_none_of_the_first_three_is_medium()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        var result = SkillProficiencyRules.Resolve(
        [
            Ai(proficiency: "basic", confidence: "high", at: Now, interview: first),
            Ai(proficiency: "basic", confidence: "high", at: Now.AddMinutes(1), interview: first),
            Ai(proficiency: "advanced", confidence: "high", at: Now.AddMinutes(2), interview: second),
        ]);

        Assert.Equal("basic", result.Proficiency);
        Assert.Equal("high", result.Confidence);
    }

    [Fact]
    public void Newest_manual_row_controls_and_ai_rows_are_ignored()
    {
        var olderManual = Id(1);
        var newerManual = Id(2);
        var result = SkillProficiencyRules.Resolve(
        [
            Ai(proficiency: "expert", confidence: "high", at: Now.AddMinutes(10), interview: Guid.NewGuid()),
            Manual("beginner", "Older override.", at: Now, createdAt: Now, id: olderManual),
            Manual("advanced", "Newest override.", at: Now.AddMinutes(1), createdAt: Now, id: newerManual),
        ]);

        Assert.Equal("advanced", result.Proficiency);
        Assert.Equal("manual", result.Source);
        Assert.Null(result.Confidence);
        Assert.Equal("Newest override.", result.ManualExplanation);
    }

    [Fact]
    public void Manual_tie_breaks_by_created_at_then_id_descending()
    {
        var createdAtTie = SkillProficiencyRules.Resolve(
        [
            Manual("beginner", "Older.", at: Now, createdAt: Now, id: Id(2)),
            Manual("expert", "Newer.", at: Now, createdAt: Now.AddMinutes(1), id: Id(1)),
        ]);
        Assert.Equal("expert", createdAtTie.Proficiency);

        var idTie = SkillProficiencyRules.Resolve(
        [
            Manual("beginner", "Lower id.", at: Now, createdAt: Now, id: Id(1)),
            Manual("advanced", "Higher id.", at: Now, createdAt: Now, id: Id(2)),
        ]);
        Assert.Equal("advanced", idTie.Proficiency);
    }

    [Fact]
    public void Newest_first_orders_by_assessed_then_created_then_id_descending()
    {
        var earlier = Ai(proficiency: "basic", at: Now, createdAt: Now, id: Id(1));
        var laterCreated = Ai(proficiency: "basic", at: Now, createdAt: Now.AddMinutes(1), id: Id(2));
        var higherId = Ai(proficiency: "basic", at: Now, createdAt: Now.AddMinutes(1), id: Id(3));
        var newestAssessed = Ai(proficiency: "basic", at: Now.AddMinutes(1), createdAt: Now, id: Id(4));

        var ordered = SkillProficiencyRules.NewestFirst([earlier, laterCreated, higherId, newestAssessed]);

        Assert.Equal([Id(4), Id(3), Id(2), Id(1)], ordered.Select(row => row.Id));
    }

    [Theory]
    [InlineData("beginner", true)]
    [InlineData("basic", true)]
    [InlineData("intermediate", true)]
    [InlineData("advanced", true)]
    [InlineData("expert", true)]
    [InlineData("Expert", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Proficiency_validation_accepts_only_the_five_labels(string? value, bool expected) =>
        Assert.Equal(expected, SkillProficiencyRules.IsValidProficiency(value));

    private static Guid Id(int value) => Guid.Parse($"00000000-0000-0000-0000-{value:000000000000}");

    private static SkillAssessmentSnapshot Ai(
        string proficiency = "intermediate",
        string? confidence = "high",
        DateTimeOffset? at = null,
        DateTimeOffset? createdAt = null,
        Guid? interview = null,
        bool qualifying = true,
        Guid? id = null) =>
        new(
            id ?? Guid.NewGuid(),
            "ai",
            proficiency,
            confidence,
            "Evidence.",
            null,
            at ?? Now,
            createdAt ?? at ?? Now,
            interview ?? Guid.NewGuid(),
            Guid.NewGuid(),
            "dotnet.async-concurrency",
            qualifying);

    private static SkillAssessmentSnapshot Manual(
        string proficiency,
        string explanation,
        DateTimeOffset at,
        DateTimeOffset createdAt,
        Guid id) =>
        new(
            id,
            "manual",
            proficiency,
            null,
            null,
            explanation,
            at,
            createdAt,
            null,
            null,
            null,
            false);
}
