using InterviewCoach.Application.PrepBank;
using InterviewCoach.Domain.PrepBank;

namespace InterviewCoach.UnitTests.PrepBank;

public sealed class PrepBankProgressRulesTests
{
    [Fact]
    public void Ratings_constants_and_valid_values_are_exact_lowercase()
    {
        Assert.Equal("needs-practice", PrepBankRatings.NeedsPractice);
        Assert.Equal("got-it", PrepBankRatings.GotIt);
        Assert.True(PrepBankRatings.IsValid(PrepBankRatings.NeedsPractice));
        Assert.True(PrepBankRatings.IsValid(PrepBankRatings.GotIt));
        Assert.False(PrepBankRatings.IsValid(null));
        Assert.False(PrepBankRatings.IsValid(""));
        Assert.False(PrepBankRatings.IsValid(" "));
        Assert.False(PrepBankRatings.IsValid("NeedsPractice"));
        Assert.False(PrepBankRatings.IsValid("Needs-practice"));
        Assert.False(PrepBankRatings.IsValid("solid"));
    }

    [Theory]
    [InlineData(null, true, null)]
    [InlineData("", true, null)]
    [InlineData("   ", true, null)]
    [InlineData(" needs-practice ", true, "needs-practice")]
    [InlineData("got-it", true, "got-it")]
    [InlineData(" got-it\t", true, "got-it")]
    [InlineData("Needs-practice", false, null)]
    [InlineData("solid", false, null)]
    public void TryNormalizeRating_trims_clears_or_rejects(string? raw, bool expected, string? expectedRating)
    {
        var result = PrepBankProgressRules.TryNormalizeRating(raw, out var rating);

        Assert.Equal(expected, result);
        Assert.Equal(expectedRating, rating);
    }

    [Fact]
    public void TryNormalizeAnswerDraft_clears_blank_trims_and_preserves_inner_whitespace()
    {
        Assert.True(PrepBankProgressRules.TryNormalizeAnswerDraft(null, out var clearedNull));
        Assert.Null(clearedNull);
        Assert.True(PrepBankProgressRules.TryNormalizeAnswerDraft("  \r\n\t ", out var clearedBlank));
        Assert.Null(clearedBlank);

        Assert.True(PrepBankProgressRules.TryNormalizeAnswerDraft(
            "  first line\n  second  line  ",
            out var draft));
        Assert.Equal("first line\n  second  line", draft);
    }

    [Fact]
    public void TryNormalizeAnswerDraft_bounds_trimmed_length_at_2000()
    {
        Assert.Equal(2000, PrepBankProgressRules.MaxAnswerDraftLength);

        var atLimit = new string('a', PrepBankProgressRules.MaxAnswerDraftLength);
        Assert.True(PrepBankProgressRules.TryNormalizeAnswerDraft($"  {atLimit}  ", out var accepted));
        Assert.Equal(atLimit, accepted);

        var overLimit = new string('a', PrepBankProgressRules.MaxAnswerDraftLength + 1);
        Assert.False(PrepBankProgressRules.TryNormalizeAnswerDraft(overLimit, out var rejected));
        Assert.Null(rejected);
    }
}
