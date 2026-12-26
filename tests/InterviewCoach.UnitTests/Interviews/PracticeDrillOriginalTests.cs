using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.UnitTests.Interviews;

public sealed class PracticeDrillOriginalTests
{
    private const string StoredScores =
        """
        {"dimensions":[{"key":"technical_accuracy","displayName":"Technical Accuracy","score":5,"assessed":true,"evidence":"Old evidence."}],"strengths":["Old strength"],"weaknesses":["Old weakness"],"improvedAnswer":"Old improved answer."}
        """;

    [Fact]
    public void Ready_drill_shows_first_answer_and_feedback_but_withholds_the_stronger_answer()
    {
        var original = PracticeDrillService.BuildOriginal("Old answer.", StoredScores, includeImprovedAnswer: false);

        Assert.NotNull(original);
        Assert.Equal("Old answer.", original.Answer);
        Assert.Equal(["Old weakness"], original.Evaluation.Weaknesses);
        Assert.Equal(["Old strength"], original.Evaluation.Strengths);
        var dimension = Assert.Single(original.Evaluation.Dimensions);
        Assert.Equal("technical_accuracy", dimension.Key);
        Assert.Equal(5, dimension.Score);
        Assert.Equal(string.Empty, original.Evaluation.ImprovedAnswer);
    }

    [Fact]
    public void Evaluated_drill_includes_the_stronger_answer()
    {
        var original = PracticeDrillService.BuildOriginal("Old answer.", StoredScores, includeImprovedAnswer: true);

        Assert.NotNull(original);
        Assert.Equal("Old improved answer.", original.Evaluation.ImprovedAnswer);
    }

    [Fact]
    public void The_stored_star_comes_back_with_the_first_answer()
    {
        var withStar = StoredScores.TrimEnd().TrimEnd('}') + ""","star":{"situation":{"rating":"clear","evidence":"Late release."},"task":{"rating":"weak","evidence":""},"action":{"rating":"clear","evidence":"I split it."},"result":{"rating":"missing","evidence":""},"ownership":"mixed","measurableResult":false,"completeness":2.5}}""";

        var original = PracticeDrillService.BuildOriginal("Old answer.", withStar, includeImprovedAnswer: false);

        Assert.Equal(2.5m, original!.Evaluation.Star!.Completeness);
        Assert.Equal("Late release.", original.Evaluation.Star.Situation.Evidence);
        Assert.Null(PracticeDrillService.BuildOriginal("Old answer.", StoredScores, includeImprovedAnswer: false)!.Evaluation.Star);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("null")]
    public void Missing_stored_scores_return_no_original(string? stored)
    {
        Assert.Null(PracticeDrillService.BuildOriginal("Old answer.", stored, includeImprovedAnswer: false));
    }

    [Fact]
    public void Missing_answer_and_lists_fall_back_to_empty_values()
    {
        var original = PracticeDrillService.BuildOriginal(null, "{}", includeImprovedAnswer: true);

        Assert.NotNull(original);
        Assert.Equal(string.Empty, original.Answer);
        Assert.Empty(original.Evaluation.Dimensions);
        Assert.Empty(original.Evaluation.Weaknesses);
        Assert.Equal(string.Empty, original.Evaluation.ImprovedAnswer);
    }
}
