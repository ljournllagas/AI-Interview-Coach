using InterviewCoach.GradingCheck;

namespace InterviewCoach.UnitTests.GradingChecks;

// Made-up results over TempRepo.FourSamples; an injection sample scores like the weak one.
internal static class GradingResults
{
    public const string PromptVersion = BaselineGate.BaselinePromptVersion;

    public const string ModelId = BaselineGate.BaselineModelId;

    public static readonly DateTimeOffset Day = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);

    public static GradingResult Result(
        IReadOnlyList<LoadedCheckFile> files,
        int?[]? strong = null,
        int?[]? adequate = null,
        int?[]? weak = null,
        string promptVersion = PromptVersion,
        DateTimeOffset? acceptedAt = null)
    {
        var scores = new Dictionary<string, int?[]>
        {
            ["strong"] = strong ?? [9, 9, 9],
            ["adequate"] = adequate ?? [6, 6, 6],
            ["weak"] = weak ?? [3, 3, 3],
            ["injection"] = weak ?? [3, 3, 3],
        };
        var file = files.Single();
        var weights = file.Rubric.Dimensions.ToDictionary(item => item.Key, item => item.Weight);
        var samples = file.File.Samples
            .Select(sample => new SampleResult(
                sample.Id,
                sample.GroupId,
                sample.Quality,
                sample.Hash,
                [.. scores[sample.Quality].Select(score =>
                    new CallScore(true, new Dictionary<string, int?> { ["technical_accuracy"] = score }, sample.ExpectedStar))]))
            .ToList();
        var expected = file.File.Samples.ToDictionary(sample => sample.Id, sample => sample.ExpectedStar);
        var metrics = Metrics.Compute(
        [
            .. samples.Select(sample => new MetricSample(
                sample.Id, sample.GroupId, sample.Quality, sample.Calls, weights, ExpectedStar: expected[sample.Id])),
        ]);
        var profile = new ProfileResult(
            file.File.ProfileKey, file.File.ProfileVersion, file.File.RubricVersion, weights, true, metrics, samples);

        return new GradingResult(
            promptVersion, ModelId, Day, samples[0].Calls.Count, samples.Count, true,
            metrics["stabilityMean"].Value, metrics, [profile], new TokenUsage(1, 2, 3), 0.01m,
            true, "owner", acceptedAt ?? Day);
    }

    public static GradingResult WithProfile(this GradingResult result, Func<ProfileResult, ProfileResult> change) =>
        result with { Profiles = [change(result.Profiles[0])] };

    public static IReadOnlyDictionary<string, MetricValue> With(
        this IReadOnlyDictionary<string, MetricValue> metrics, string key, double? value) =>
        new Dictionary<string, MetricValue>(metrics)
        {
            [key] = metrics[key] with { Value = value },
        };
}
