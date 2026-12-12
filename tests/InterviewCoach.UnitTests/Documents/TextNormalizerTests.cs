using InterviewCoach.Infrastructure.Documents.Extraction;

namespace InterviewCoach.UnitTests.Documents;

public sealed class TextNormalizerTests
{
    [Theory]
    [InlineData("a\r\nb\rc", "a\nb\nc")]
    [InlineData("  a\n\n \n\n\nb  ", "a\n\nb")]
    [InlineData("\n\n", "")]
    public void Normalises(string input, string expected)
    {
        Assert.Equal(expected, TextNormalizer.Normalize(input));
    }
}
