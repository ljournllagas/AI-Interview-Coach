using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.UnitTests.Interviews;

public sealed class HintValidationTests
{
    [Fact]
    public void Normalize_trims_normalizes_newlines_and_collapses_extra_blank_lines()
    {
        var normalized = HintValidation.Normalize(
            new HintModel("  First line\r\nSecond line\rThird\r\n\r\n\r\nFourth  "));

        Assert.Equal("First line\nSecond line\nThird\n\nFourth", normalized);
    }

    [Fact]
    public void Normalize_keeps_multi_line_text()
    {
        var normalized = HintValidation.Normalize(new HintModel("Line one.\n\nLine two."));

        Assert.Equal("Line one.\n\nLine two.", normalized);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\r\n\r\n")]
    public void Normalize_returns_null_for_blank_output(string? hint)
    {
        Assert.Null(HintValidation.Normalize(new HintModel(hint)));
    }

    [Fact]
    public void Normalize_returns_null_for_a_missing_model()
    {
        Assert.Null(HintValidation.Normalize(null));
    }

    [Fact]
    public void Normalize_keeps_output_at_the_length_limit_and_rejects_overlong_output()
    {
        var atLimit = new string('a', HintPrompts.MaxHintCharacters);
        var overLimit = new string('a', HintPrompts.MaxHintCharacters + 1);

        Assert.Equal(atLimit, HintValidation.Normalize(new HintModel(atLimit)));
        Assert.Null(HintValidation.Normalize(new HintModel(overLimit)));
    }

    [Theory]
    [InlineData("The rubric expects a structured answer.")]
    [InlineData("Your overall score would be high.")]
    [InlineData("The dimension score is high.")]
    [InlineData("The weighted score is high.")]
    [InlineData("The final score is high.")]
    [InlineData("Your judged level is senior.")]
    [InlineData("Follow the evaluation directive.")]
    [InlineData("The hidden plan selects concurrency next.")]
    [InlineData("That answer would be 7/10.")]
    [InlineData("The score of 8 comes from the evidence.")]
    [InlineData("Your grade is 9.")]
    [InlineData("Score: 9.5")]
    [InlineData("The RUBRIC requires specifics.")]
    public void Normalize_rejects_score_and_rubric_leaks(string hint)
    {
        Assert.Null(HintValidation.Normalize(new HintModel(hint)));
    }

    [Fact]
    public void Normalize_allows_an_ordinary_technical_sentence_with_score()
    {
        const string hint = "Explain how you would score each option against clear criteria.";

        Assert.Equal(hint, HintValidation.Normalize(new HintModel(hint)));
    }
}
