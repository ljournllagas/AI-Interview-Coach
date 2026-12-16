using InterviewCoach.Infrastructure.PrepBriefs;

namespace InterviewCoach.UnitTests.PrepBriefs;

public sealed class PrepBriefContentReaderTests
{
    [Fact]
    public void TryReadQuestion_normalizes_the_selected_question()
    {
        var ok = PrepBriefContentReader.TryReadQuestion(
            """{"summary":"x","likelyQuestions":[{"question":"  Tell me about a conflict.  ","kind":" Behavioral "}]}""",
            0,
            out var question,
            out var kind);

        Assert.True(ok);
        Assert.Equal("Tell me about a conflict.", question);
        Assert.Equal("behavioral", kind);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-json")]
    [InlineData("null")]
    [InlineData("""{"summary":"x"}""")]
    [InlineData("""{"summary":"x","likelyQuestions":null}""")]
    [InlineData("""{"summary":"x","likelyQuestions":[null]}""")]
    [InlineData("""{"summary":"x","likelyQuestions":[{"question":"  ","kind":"technical"}]}""")]
    [InlineData("""{"summary":"x","likelyQuestions":[{"question":"Q","kind":"coding"}]}""")]
    public void TryReadQuestion_rejects_unreadable_or_unusable_content(string? content)
    {
        Assert.False(PrepBriefContentReader.TryReadQuestion(content, 0, out _, out _));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void TryReadQuestion_rejects_out_of_range_index(int index)
    {
        var content = """{"summary":"x","likelyQuestions":[{"question":"Q","kind":"technical"}]}""";

        Assert.False(PrepBriefContentReader.TryReadQuestion(content, index, out _, out _));
    }
}
