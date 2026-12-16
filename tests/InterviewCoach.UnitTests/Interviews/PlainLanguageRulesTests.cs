using System.Text.RegularExpressions;
using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.UnitTests.Interviews;

public sealed class PlainLanguageRulesTests
{
    [Theory]
    [InlineData("rubric")]
    [InlineData("weight")]
    [InlineData("score")]
    [InlineData("plan")]
    public void Rules_do_not_contain_forbidden_whole_words(string word)
    {
        var pattern = new Regex($@"\b{Regex.Escape(word)}\b", RegexOptions.IgnoreCase);

        Assert.DoesNotMatch(pattern, PlainLanguageRules.AskRules);
        Assert.DoesNotMatch(pattern, PlainLanguageRules.FeedbackRules);
    }

    [Fact]
    public void Rules_state_short_sentences_active_voice_and_common_words()
    {
        Assert.Contains("20 words", PlainLanguageRules.AskRules);
        Assert.Contains("active voice", PlainLanguageRules.AskRules);
        Assert.Contains("one question", PlainLanguageRules.AskRules);
        Assert.Contains("20 words", PlainLanguageRules.FeedbackRules);
        Assert.Contains("active voice", PlainLanguageRules.FeedbackRules);
    }
}
