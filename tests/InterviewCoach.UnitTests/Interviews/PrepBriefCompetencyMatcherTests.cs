using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.UnitTests.Interviews;

public sealed class PrepBriefCompetencyMatcherTests
{
    private static readonly PrepBriefCompetencyOption[] Options =
    [
        new("first", "C# type system", "Value and reference types and generics.", "{}", 0),
        new("second", "Async and concurrency", "Async await, cancellation and retries.", "{}", 1),
    ];

    [Fact]
    public void Match_returns_null_for_empty_options()
    {
        Assert.Null(PrepBriefCompetencyMatcher.Match("How do retries work?", []));
    }

    [Fact]
    public void Match_chooses_highest_token_overlap()
    {
        var matched = PrepBriefCompetencyMatcher.Match(
            "How do you handle retries and cancellation?",
            Options);

        Assert.Equal("second", matched?.Key);
    }

    [Fact]
    public void Match_ties_by_sort_order_and_ignores_stopwords_and_short_tokens()
    {
        Assert.Equal("first", PrepBriefCompetencyMatcher.Match("with the from and a b c", Options)?.Key);
        var tie = new[]
        {
            new PrepBriefCompetencyOption("a", "Alpha", "Widget", "{}", 5),
            new PrepBriefCompetencyOption("b", "Beta", "Widget", "{}", 2),
        };
        Assert.Equal("b", PrepBriefCompetencyMatcher.Match("widget", tie)?.Key);
    }
}
