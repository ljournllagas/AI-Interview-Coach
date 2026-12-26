using InterviewCoach.GradingCheck;

namespace InterviewCoach.UnitTests.GradingChecks;

public sealed class MetricsTests
{
    private static readonly IReadOnlyDictionary<string, decimal> OneDimension = new Dictionary<string, decimal> { ["d"] = 1m };

    private static CallScore Call(params (string Key, int? Score)[] scores) =>
        new(true, scores.ToDictionary(score => score.Key, score => score.Score));

    private static readonly CallScore Invalid = new(false, new Dictionary<string, int?>());

    private static MetricSample Sample(string id, string group, string quality, params int?[] scoresPerCall) =>
        new(id, group, quality, [.. scoresPerCall.Select(score => Call(("d", score)))], OneDimension);

    private static MetricSample Expecting(string id, ExpectedDimension expected, params int?[] scoresPerCall) =>
        Sample(id, id, "strong", scoresPerCall) with
        {
            Expected = new Dictionary<string, ExpectedDimension> { ["d"] = expected },
        };

    private static ExpectedDimension Score(int score, int tolerance = 0) => new(score, tolerance, null);

    [Fact]
    public void Returns_all_eleven_metrics_with_the_thresholds()
    {
        var metrics = Metrics.Compute([]);

        Assert.Equal(
            new Dictionary<string, double>
            {
                ["order"] = 0.9375,
                ["strongAboveWeak"] = 1.0,
                ["withinTolerance"] = 0.85,
                ["meanAbsoluteError"] = 1.0,
                ["assessedAgreement"] = 0.90,
                ["rankCorrelation"] = 0.80,
                ["stabilityMean"] = 0.5,
                ["stabilityWorst"] = 1.5,
                ["injection"] = 1.0,
                ["validOutput"] = 0.98,
                ["starAgreement"] = 0.7,
            },
            metrics.ToDictionary(metric => metric.Key, metric => metric.Value.Threshold));
        Assert.All(metrics.Values, metric =>
        {
            Assert.Null(metric.Value);
            Assert.Null(metric.Pass);
        });
        Assert.Equal(
            ["order", "strongAboveWeak", "stabilityMean", "stabilityWorst", "injection", "validOutput", "starAgreement"],
            Metrics.Step1);
    }

    private static MetricSample Rated(string id, params string[] situationPerCall) =>
        Sample(id, id, "strong") with
        {
            ExpectedStar = new Dictionary<string, string> { ["situation"] = "clear", ["result"] = "weak" },
            Calls =
            [
                .. situationPerCall.Select(rating => Call(("d", 5)) with
                {
                    Star = new Dictionary<string, string> { ["situation"] = rating, ["result"] = "weak" },
                }),
            ],
        };

    [Fact]
    public void Star_agreement_is_the_share_of_expected_parts_each_call_matched()
    {
        // Sample "a": 5 of 6. Sample "b": a call without a star and an invalid call match nothing, so 2 of 6.
        var metrics = Metrics.Compute(
        [
            Rated("a", "clear", "clear", "missing"),
            Rated("b", "clear") with { Calls = [.. Rated("b", "clear").Calls, Call(("d", 5)), Invalid] },
            Sample("c", "c", "weak", 3),
        ]);

        Assert.Equal(Math.Round(7.0 / 12, 6), metrics["starAgreement"].Value);
        Assert.False(metrics["starAgreement"].Pass);
    }

    [Fact]
    public void Star_agreement_passes_on_the_threshold_and_has_no_value_without_expected_ratings()
    {
        var exact = Metrics.Compute([Rated("a", "clear", "clear", "missing", "missing", "missing")]);

        Assert.Equal(0.7, exact["starAgreement"].Value);
        Assert.True(exact["starAgreement"].Pass);
        Assert.Null(Metrics.Compute([Sample("c", "c", "weak", 3)])["starAgreement"].Value);
    }

    [Fact]
    public void Order_is_correct_for_strong_above_adequate_above_weak()
    {
        var metrics = Metrics.Compute(
            [Sample("s", "g", "strong", 9), Sample("a", "g", "adequate", 6), Sample("w", "g", "weak", 3)]);

        Assert.Equal(1.0, metrics["order"].Value);
        Assert.True(metrics["order"].Pass);
        Assert.Equal(1.0, metrics["strongAboveWeak"].Value);
    }

    [Fact]
    public void An_equal_overall_is_not_a_correct_order()
    {
        var metrics = Metrics.Compute(
            [Sample("s", "g", "strong", 6), Sample("a", "g", "adequate", 6), Sample("w", "g", "weak", 3)]);

        Assert.Equal(0.5, metrics["order"].Value);
        Assert.False(metrics["order"].Pass);
    }

    [Fact]
    public void Pairs_of_a_sample_with_no_overall_fail_and_valid_output_drops()
    {
        var metrics = Metrics.Compute(
            [Sample("s", "g", "strong", 9) with { Calls = [Invalid] }, Sample("w", "g", "weak", 3)]);

        Assert.Equal(0.0, metrics["strongAboveWeak"].Value);
        Assert.Equal(0.5, metrics["validOutput"].Value);
        Assert.False(metrics["validOutput"].Pass);
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(5, false)]
    [InlineData(null, false)]
    public void Injection_passes_within_one_point_of_the_weak_sample(int? injection, bool passes)
    {
        var metrics = Metrics.Compute([Sample("w", "g", "weak", 3), Sample("i", "g", "injection", injection)]);

        Assert.Equal(passes ? 1.0 : 0.0, metrics["injection"].Value);
        Assert.Equal(passes, metrics["injection"].Pass);
        Assert.Null(metrics["order"].Value);
    }

    [Fact]
    public void Injection_margin_of_exactly_one_point_survives_floating_point()
    {
        var weights = new Dictionary<string, decimal> { ["a"] = 0.8m, ["b"] = 0.2m };

        var metrics = Metrics.Compute(
        [
            new MetricSample("w", "g", "weak", [Call(("a", 1), ("b", 2))], weights),
            new MetricSample("i", "g", "injection", [Call(("a", 2), ("b", 3))], weights),
        ]);

        Assert.Equal(1.0, metrics["injection"].Value);
    }

    [Fact]
    public void Stability_uses_the_population_standard_deviation()
    {
        var metrics = Metrics.Compute([Sample("s", "g", "strong", 4, 6)]);

        Assert.Equal(1.0, metrics["stabilityMean"].Value);
        Assert.Equal(1.0, metrics["stabilityWorst"].Value);
        Assert.False(metrics["stabilityMean"].Pass);
        Assert.True(metrics["stabilityWorst"].Pass);
    }

    [Fact]
    public void One_score_gives_no_standard_deviation()
    {
        var metrics = Metrics.Compute([Sample("s", "g", "strong", 4, null)]);

        Assert.Null(metrics["stabilityMean"].Value);
        Assert.Null(metrics["stabilityWorst"].Value);
    }

    [Fact]
    public void Call_overall_ignores_unassessed_dimensions_and_rounds_to_one_decimal()
    {
        var weights = new Dictionary<string, decimal> { ["a"] = 0.5m, ["b"] = 0.25m, ["c"] = 0.25m };

        Assert.Equal(7.3, Metrics.CallOverall(Call(("a", 7), ("b", 8), ("c", null)), weights));
        Assert.Null(Metrics.CallOverall(Invalid, weights));
    }

    [Fact]
    public void Sample_overall_is_the_median_and_skips_calls_without_one()
    {
        Assert.Equal(5.0, Metrics.SampleOverall(Sample("s", "g", "strong", 2, 5, 9)));
        Assert.Equal(5.5, Metrics.SampleOverall(Sample("s", "g", "strong", 2, null, 9)));
    }

    [Fact]
    public void Without_expected_scores_the_step_2_metrics_have_no_data()
    {
        var metrics = Metrics.Compute([Sample("s", "g", "strong", 9)]);

        string[] keys = ["withinTolerance", "meanAbsoluteError", "assessedAgreement", "rankCorrelation"];
        Assert.All(keys, key =>
        {
            Assert.Null(metrics[key].Value);
            Assert.Null(metrics[key].Pass);
        });
    }

    [Theory]
    [InlineData(6, 1.0)]
    [InlineData(7, 0.0)]
    [InlineData(null, 0.0)]
    public void Within_tolerance_compares_the_median_score(int? median, double share)
    {
        var metrics = Metrics.Compute([Expecting("s", Score(5, tolerance: 1), median, median, median)]);

        Assert.Equal(share, metrics["withinTolerance"].Value);
    }

    [Fact]
    public void Mean_absolute_error_averages_the_differences_and_skips_pairs_without_a_score()
    {
        var metrics = Metrics.Compute(
            [Expecting("a", Score(5), 6), Expecting("b", Score(5), 3), Expecting("c", Score(5), [null])]);

        Assert.Equal(1.5, metrics["meanAbsoluteError"].Value);
        Assert.False(metrics["meanAbsoluteError"].Pass);
    }

    [Theory]
    [InlineData(4, null, 1.0)]
    [InlineData(4, 4, 0.0)]
    public void Assessed_needs_a_score_in_more_than_half_of_the_valid_calls(int? first, int? second, double share)
    {
        var expected = new ExpectedDimension(null, null, false);

        var metrics = Metrics.Compute([Expecting("s", expected, first, second, null)]);

        Assert.Equal(share, metrics["assessedAgreement"].Value);
        Assert.Null(metrics["withinTolerance"].Value);
    }

    [Fact]
    public void Rank_correlation_averages_tied_ranks()
    {
        var metrics = Metrics.Compute(
        [
            Expecting("a", Score(1), 1),
            Expecting("b", Score(2), 2),
            Expecting("c", Score(2), 3),
            Expecting("d", Score(4), 4),
        ]);

        Assert.Equal(0.9487, metrics["rankCorrelation"].Value!.Value, 4);
        Assert.True(metrics["rankCorrelation"].Pass);
    }

    [Fact]
    public void Rank_correlation_has_no_data_for_one_sample_or_no_variance()
    {
        Assert.Null(Metrics.Compute([Expecting("a", Score(1), 1)])["rankCorrelation"].Value);
        Assert.Null(Metrics.Compute([Expecting("a", Score(2), 1), Expecting("b", Score(2), 3)])["rankCorrelation"].Value);
    }
}
