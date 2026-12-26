using InterviewCoach.GradingCheck;

namespace InterviewCoach.UnitTests.GradingChecks;

public sealed class BaselineGateTests : IDisposable
{
    private const string NewPrompt = "answer-eval-7";

    private readonly TempRepo repo = new();
    private readonly IReadOnlyList<LoadedCheckFile> files;

    public BaselineGateTests()
    {
        repo.Write(TempRepo.FourSamples());
        files = CheckSets.Load(repo.Root);
    }

    public void Dispose() => repo.Dispose();

    private IReadOnlyList<string> Check(params GradingResult[] results) =>
        BaselineGate.Check(results, files, results.Length == 0 ? GradingResults.PromptVersion : results[^1].PromptVersion,
            GradingResults.ModelId);

    private GradingResult Good(string promptVersion = GradingResults.PromptVersion) =>
        GradingResults.Result(files, promptVersion: promptVersion);

    [Fact]
    public void Fails_without_an_accepted_result_for_the_pair()
    {
        Assert.Single(Check());
        Assert.Single(Check(Good() with { Accepted = false }));
        Assert.Single(Check(Good() with { AcceptedBy = null }));
        Assert.Single(Check(Good() with { AcceptedAt = null }));
        Assert.Single(BaselineGate.Check([Good()], files, GradingResults.PromptVersion, "other-model"));
        Assert.Empty(Check(Good()));
    }

    [Fact]
    public void The_newest_accepted_result_is_the_current_one()
    {
        var older = Good() with { Repeats = 2, AcceptedAt = GradingResults.Day.AddDays(-1) };

        Assert.Empty(Check(older, Good()));
        Assert.Empty(Check(Good(), older));
        Assert.NotEmpty(Check(Good(), Good() with { Repeats = 2, AcceptedAt = GradingResults.Day.AddDays(1) }));
    }

    [Theory]
    [InlineData("repeats 2", "repeats")]
    [InlineData("a sample missing", "dotnet:async-concurrency:mid:weak:01")]
    [InlineData("valid output 0.94", "Valid output")]
    [InlineData("a null step 1 metric", "injection")]
    [InlineData("a null step 1 metric of a profile", "order")]
    [InlineData("another profile version", "profileVersion")]
    [InlineData("a profile without a check file", "no check file")]
    public void Fails_on_an_incomplete_or_outdated_result(string fault, string named)
    {
        var good = Good();
        Assert.Empty(Check(good));

        var bad = fault switch
        {
            "repeats 2" => good with { Repeats = 2 },
            "a sample missing" => good.WithProfile(profile => profile with { Samples = [.. profile.Samples.Take(2)] }),
            "valid output 0.94" => good with { Metrics = good.Metrics.With("validOutput", 0.94) },
            "a null step 1 metric" => good with { Metrics = good.Metrics.With("injection", null) },
            "a null step 1 metric of a profile" =>
                good.WithProfile(profile => profile with { Metrics = profile.Metrics.With("order", null) }),
            "another profile version" => good.WithProfile(profile => profile with { ProfileVersion = 2 }),
            _ => good.WithProfile(profile => profile with { ProfileKey = "gone" }),
        };

        var failures = Check(bad);

        Assert.Contains(failures, failure => failure.Contains(named, StringComparison.Ordinal));
    }

    [Fact]
    public void A_changed_answer_fails_and_names_the_sample()
    {
        var good = Good();
        Assert.Empty(Check(good));
        var file = TempRepo.FourSamples();
        file["samples"]![1]!["answer"] = "another answer";
        repo.Write(file);

        var failures = BaselineGate.Check([good], CheckSets.Load(repo.Root), good.PromptVersion, good.ModelId);

        Assert.Contains("dotnet:async-concurrency:mid:adequate:01", Assert.Single(failures), StringComparison.Ordinal);
    }

    [Fact]
    public void A_new_pair_needs_a_baseline()
    {
        Assert.Empty(Check(Good(), Good(NewPrompt)));

        Assert.Single(Check(Good(NewPrompt)));
    }

    [Fact]
    public void A_ratio_metric_fails_below_both_its_threshold_and_the_baseline()
    {
        Assert.Empty(Check(Good(), Good(NewPrompt)));
        var worse = GradingResults.Result(files, strong: [6, 6, 6], promptVersion: NewPrompt);

        Assert.Contains("order", Assert.Single(Check(Good(), worse)), StringComparison.Ordinal);
        Assert.Empty(Check(GradingResults.Result(files, strong: [6, 6, 6]), worse));
    }

    [Theory]
    [InlineData(0.4, true)]
    [InlineData(0.3, false)]
    public void A_stability_metric_fails_above_its_threshold_and_above_the_baseline_plus_noise(double noise, bool passes)
    {
        // Population standard deviations over five repeats: one point of spread 0.4, two points 0.8.
        var baseline = GradingResults.Result(
            files, strong: [9, 9, 9, 9, 10], adequate: [6, 6, 6, 6, 7], weak: [3, 3, 3, 3, 4]) with { NoiseLimit = noise };
        var current = GradingResults.Result(
            files, strong: [8, 8, 8, 8, 10], adequate: [5, 5, 5, 5, 7], weak: [2, 2, 2, 2, 4], promptVersion: NewPrompt);

        var failures = Check(baseline, current);

        Assert.Equal(passes, failures.Count == 0);
    }

    [Fact]
    public void A_stability_metric_under_its_threshold_passes_above_the_baseline()
    {
        var current = GradingResults.Result(
            files, strong: [9, 9, 9, 9, 10], adequate: [6, 6, 6, 6, 7], weak: [3, 3, 3, 3, 4], promptVersion: NewPrompt);

        Assert.Empty(Check(Good(), current));
    }

    [Theory]
    [InlineData(0.7, true)]
    [InlineData(0.69, false)]
    public void Star_agreement_below_the_threshold_fails_the_gate(double value, bool passes)
    {
        var rated = LoadRated();
        var good = GradingResults.Result(rated, promptVersion: NewPrompt);
        var current = good with { Metrics = good.Metrics.With("starAgreement", value) };
        current = current.WithProfile(profile => profile with { Metrics = profile.Metrics.With("starAgreement", value) });

        var failures = BaselineGate.Check(
            [GradingResults.Result(rated), current], rated, NewPrompt, GradingResults.ModelId);

        Assert.Equal(passes, failures.Count == 0);
        Assert.All(failures, failure => Assert.Contains("starAgreement", failure, StringComparison.Ordinal));
    }

    [Fact]
    public void Star_agreement_needs_a_value_only_where_the_check_file_expects_ratings()
    {
        var rated = LoadRated();
        var good = GradingResults.Result(rated);
        var missing = good.WithProfile(profile => profile with { Metrics = profile.Metrics.With("starAgreement", null) });

        Assert.Contains(
            "starAgreement", Assert.Single(BaselineGate.Completeness(missing, rated)), StringComparison.Ordinal);
        Assert.Empty(BaselineGate.Completeness(Good(), files));
    }

    // FourSamples plus one behavioral sample with expected ratings, its result matching them.
    private IReadOnlyList<LoadedCheckFile> LoadRated()
    {
        var file = TempRepo.FourSamples();
        file["samples"]!.AsArray().Add(TempRepo.BehavioralSample());
        repo.Write(file);
        return CheckSets.Load(repo.Root);
    }

    [Fact]
    public void Without_shared_samples_the_recorded_pass_of_the_current_result_decides()
    {
        var baseline = Good().WithProfile(profile => profile with
        {
            Samples = [.. profile.Samples.Select(sample => sample with { Hash = "older" })],
        });
        Assert.Empty(Check(baseline, Good(NewPrompt)));
        var failing = GradingResults.Result(files, strong: [6, 6, 6], promptVersion: NewPrompt);

        Assert.Contains("order", Assert.Single(Check(baseline, failing)), StringComparison.Ordinal);
    }
}
