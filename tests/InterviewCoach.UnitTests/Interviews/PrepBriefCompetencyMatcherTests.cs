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
        Assert.Null(PrepBriefCompetencyMatcher.Match("with the from and a b c", Options));
        var tie = new[]
        {
            new PrepBriefCompetencyOption("a", "Alpha", "Widget", "{}", 5),
            new PrepBriefCompetencyOption("b", "Beta", "Widget", "{}", 2),
        };
        Assert.Equal("b", PrepBriefCompetencyMatcher.Match("widget", tie)?.Key);
    }

    [Fact]
    public void MatchConfident_returns_best_with_score_two_and_strict_lead()
    {
        var a = new PrepBriefCompetencyOption(
            "a",
            "Async and concurrency",
            "Tasks, cancellation and thread pool behaviour.",
            "{}",
            1);
        var b = new PrepBriefCompetencyOption(
            "b",
            "Messaging workflows",
            "Queues, retries and dead-lettering.",
            "{}",
            2);

        Assert.Equal(
            "a",
            PrepBriefCompetencyMatcher.MatchConfident(
                "Cancellation and thread pool tuning",
                [a, b])?.Key);
    }

    [Fact]
    public void MatchConfident_requires_score_two()
    {
        var a = new PrepBriefCompetencyOption(
            "a",
            "Async and concurrency",
            "Tasks, cancellation and thread pool behaviour.",
            "{}",
            1);
        var b = new PrepBriefCompetencyOption(
            "b",
            "Messaging workflows",
            "Queues, retries and dead-lettering.",
            "{}",
            2);

        Assert.Null(PrepBriefCompetencyMatcher.MatchConfident("Queues only", [a, b]));
    }

    [Fact]
    public void MatchConfident_returns_null_on_tie()
    {
        var a = new PrepBriefCompetencyOption(
            "a",
            "Async and concurrency",
            "Tasks, cancellation and thread pool behaviour.",
            "{}",
            1);
        var b = new PrepBriefCompetencyOption(
            "b",
            "Messaging workflows",
            "Queues, retries and dead-lettering.",
            "{}",
            2);
        var c = new PrepBriefCompetencyOption("c", "Retry queues", "Queues and retries.", "{}", 3);

        Assert.Null(PrepBriefCompetencyMatcher.MatchConfident("queues retries", [a, b, c]));
    }

    [Fact]
    public void MatchConfident_returns_null_for_blank_text_or_no_options()
    {
        var a = new PrepBriefCompetencyOption(
            "a",
            "Async and concurrency",
            "Tasks, cancellation and thread pool behaviour.",
            "{}",
            1);
        var b = new PrepBriefCompetencyOption(
            "b",
            "Messaging workflows",
            "Queues, retries and dead-lettering.",
            "{}",
            2);

        Assert.Null(PrepBriefCompetencyMatcher.MatchConfident("   ", [a, b]));
        Assert.Null(PrepBriefCompetencyMatcher.MatchConfident(
            "Cancellation and thread pool tuning",
            []));
    }

    [Fact]
    public void Match_is_unchanged_for_single_overlap()
    {
        var a = new PrepBriefCompetencyOption(
            "a",
            "Async and concurrency",
            "Tasks, cancellation and thread pool behaviour.",
            "{}",
            1);
        var b = new PrepBriefCompetencyOption(
            "b",
            "Messaging workflows",
            "Queues, retries and dead-lettering.",
            "{}",
            2);

        Assert.Equal("b", PrepBriefCompetencyMatcher.Match("Queues only", [a, b])?.Key);
    }
}
