using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.UnitTests.Interviews;

public sealed class EvaluationLevelProgressionTests
{
    [Theory]
    [InlineData("mid", 8.0, "senior")]
    [InlineData("mid", 4.0, "junior")]
    [InlineData("mid", 6.0, "mid")]
    [InlineData("junior", 4.0, "junior")]
    [InlineData("architect", 9.0, "architect")]
    [InlineData("unknown", 9.0, "senior")]
    [InlineData("", 3.0, "junior")]
    [InlineData("senior", null, "senior")]
    public void Next_steps_and_clamps_levels(string current, double? average, string expected)
    {
        Assert.Equal(expected, EvaluationLevelProgression.Next(current, average is null ? null : (decimal)average));
    }

    [Fact]
    public void Average_assessed_score_ignores_untolerated_inputs_and_averages_assessed_scores()
    {
        Assert.Null(EvaluationLevelProgression.AverageAssessedScore(null));
        Assert.Null(EvaluationLevelProgression.AverageAssessedScore("not json"));
        Assert.Null(EvaluationLevelProgression.AverageAssessedScore("{}"));
        Assert.Null(EvaluationLevelProgression.AverageAssessedScore("{\"dimensions\":null}"));
        Assert.Null(EvaluationLevelProgression.AverageAssessedScore("""
            {"dimensions":[{"key":"a","displayName":"A","score":null,"assessed":false,"evidence":""},{"key":"b","displayName":"B","score":9,"assessed":false,"evidence":""}]}
            """));
        Assert.Equal(7.5m, EvaluationLevelProgression.AverageAssessedScore("""
            {"dimensions":[{"key":"a","displayName":"A","score":7,"assessed":true,"evidence":"x"},{"key":"b","displayName":"B","score":8,"assessed":true,"evidence":"y"},{"key":"c","displayName":"C","score":1,"assessed":false,"evidence":"z"},null]}
            """));
    }
}
