using InterviewCoach.Application.AnswerCoach;

namespace InterviewCoach.UnitTests.AnswerCoach;

public sealed class AnswerCoachRulesTests
{
    [Fact]
    public void Source_constants_and_lengths_are_exact()
    {
        Assert.Equal("prep_bank", AnswerCoachSources.PrepBank);
        Assert.Equal("interview_drill", AnswerCoachSources.InterviewDrill);
        Assert.Equal(["prep_bank", "interview_drill"], AnswerCoachSources.All);
        Assert.Equal(2000, AnswerCoachRules.MaxAnswerLength);
        Assert.Equal(2000, AnswerCoachRules.MaxQuestionLength);
        Assert.Equal(
            (404, "CAREER_PROFILE_NOT_FOUND", "Career Profile not found."),
            AnswerCoachErrors.CareerProfileNotFound);
    }

    [Fact]
    public void TryNormalizeAnswer_accepts_trimmed_outer_whitespace_only()
    {
        Assert.True(AnswerCoachRules.TryNormalizeAnswer("a", out var single));
        Assert.Equal("a", single);

        Assert.True(AnswerCoachRules.TryNormalizeAnswer("  hello\nworld  ", out var spaced));
        Assert.Equal("hello\nworld", spaced);

        Assert.True(AnswerCoachRules.TryNormalizeAnswer(" line one\r\nline two ", out var crlf));
        Assert.Equal("line one\r\nline two", crlf);

        var exact = new string('x', 2000);
        Assert.True(AnswerCoachRules.TryNormalizeAnswer(exact, out var exactResult));
        Assert.Equal(2000, exactResult.Length);
        Assert.True(AnswerCoachRules.TryNormalizeAnswer($"  {exact}  ", out var padded));
        Assert.Equal(exact, padded);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public void TryNormalizeAnswer_rejects_missing_or_blank(string? raw)
    {
        Assert.False(AnswerCoachRules.TryNormalizeAnswer(raw, out var answer));
        Assert.Equal(string.Empty, answer);
    }

    [Fact]
    public void TryNormalizeAnswer_rejects_over_limit_and_utf16_length_counts_surrogates()
    {
        Assert.False(AnswerCoachRules.TryNormalizeAnswer(new string('x', 2001), out var tooLong));
        Assert.Equal(string.Empty, tooLong);

        var padded = new string('x', 2000) + "😀";
        Assert.False(AnswerCoachRules.TryNormalizeAnswer(padded, out var surrogate));
        Assert.Equal(string.Empty, surrogate);
    }

    [Fact]
    public void TryNormalizeQuestion_applies_the_same_rules()
    {
        Assert.True(AnswerCoachRules.TryNormalizeQuestion("  what is boxing?\n  ", out var trimmed));
        Assert.Equal("what is boxing?", trimmed);

        var exact = new string('q', 2000);
        Assert.True(AnswerCoachRules.TryNormalizeQuestion(exact, out var exactResult));
        Assert.Equal(exact, exactResult);

        Assert.False(AnswerCoachRules.TryNormalizeQuestion(null, out var missing));
        Assert.Equal(string.Empty, missing);
        Assert.False(AnswerCoachRules.TryNormalizeQuestion("  ", out var blank));
        Assert.Equal(string.Empty, blank);
        Assert.False(AnswerCoachRules.TryNormalizeQuestion(new string('q', 2001), out var tooLong));
        Assert.Equal(string.Empty, tooLong);
    }
}
