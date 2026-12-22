using InterviewCoach.Application.Glossary;
using InterviewCoach.Domain.Glossary;

namespace InterviewCoach.UnitTests.Glossary;

public sealed class GlossaryTermProgressRulesTests
{
    [Fact]
    public void Rating_constants_and_allowlist_use_expected_values()
    {
        Assert.Equal("needs-practice", GlossaryTermRatings.NeedsPractice);
        Assert.Equal("got-it", GlossaryTermRatings.GotIt);
        Assert.Equal(["needs-practice", "got-it"], GlossaryTermProgressRules.AllowedRatings);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Normalize_rating_treats_null_and_blank_as_no_rating(string? raw)
    {
        Assert.True(GlossaryTermProgressRules.TryNormalizeRating(raw, out var normalized));
        Assert.Null(normalized);
    }

    [Theory]
    [InlineData("needs-practice", "needs-practice")]
    [InlineData(" needs-practice ", "needs-practice")]
    [InlineData("got-it", "got-it")]
    [InlineData("\tgot-it\n", "got-it")]
    public void Normalize_rating_trims_allowed_values(string raw, string expected)
    {
        Assert.True(GlossaryTermProgressRules.TryNormalizeRating(raw, out var normalized));
        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData("Needs-Practice")]
    [InlineData("GOT-IT")]
    [InlineData("solid")]
    [InlineData("needs-practice extra")]
    [InlineData("needs practice")]
    public void Normalize_rating_rejects_unknown_or_wrong_case_values(string raw)
    {
        Assert.False(GlossaryTermProgressRules.TryNormalizeRating(raw, out var normalized));
        Assert.Null(normalized);
    }
}
