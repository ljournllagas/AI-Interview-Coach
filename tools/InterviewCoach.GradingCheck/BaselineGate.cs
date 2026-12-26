using System.Globalization;

namespace InterviewCoach.GradingCheck;

// What dotnet test holds the committed results to: no AI call.
public static class BaselineGate
{
    public const string BaselinePromptVersion = "answer-eval-6";
    public const string BaselineModelId = "gemini-4-hydrogen";
    private const string StarAgreement = "starAgreement";

    // Empty means the gate passes. Each string is one failure.
    public static IReadOnlyList<string> Check(
        IReadOnlyList<GradingResult> results, IReadOnlyList<LoadedCheckFile> files, string promptVersion, string modelId)
    {
        var current = Newest(results, promptVersion, modelId);
        if (current is null)
        {
            return
            [
                $"No accepted result for prompt version '{promptVersion}' and model '{modelId}'. "
                + "Run the grading check and accept the result (tests/grading-checks/README.md).",
            ];
        }

        var failures = new List<string>(Completeness(current, files));
        foreach (var profile in current.Profiles)
        {
            var file = files.FirstOrDefault(item => item.File.ProfileKey == profile.ProfileKey)?.File;
            if (file is null)
            {
                failures.Add($"{profile.ProfileKey}: the result has a profile with no check file.");
                continue;
            }

            if (profile.ProfileVersion != file.ProfileVersion)
            {
                failures.Add(
                    $"{profile.ProfileKey}: the result has profileVersion {profile.ProfileVersion}, the check file has {file.ProfileVersion}.");
            }

            foreach (var sample in profile.Samples)
            {
                if (file.Samples.FirstOrDefault(item => item.Id == sample.Id)?.Hash != sample.Hash)
                {
                    failures.Add($"{sample.Id}: the sample changed after the result was accepted.");
                }
            }
        }

        // The baseline has no rated samples, so this metric is held to its threshold and not compared.
        foreach (var profile in current.Profiles)
        {
            if (profile.Metrics.GetValueOrDefault(StarAgreement) is { Value: { } value } metric && value < metric.Threshold)
            {
                failures.Add(string.Create(
                    CultureInfo.InvariantCulture,
                    $"{profile.ProfileKey}: {StarAgreement} is {value}, below the threshold {metric.Threshold}."));
            }
        }

        if (promptVersion == BaselinePromptVersion && modelId == BaselineModelId)
        {
            return failures;
        }

        var baseline = Newest(results, BaselinePromptVersion, BaselineModelId);
        if (baseline is null)
        {
            failures.Add($"No accepted baseline result for '{BaselinePromptVersion}' and '{BaselineModelId}'.");
            return failures;
        }

        foreach (var profile in current.Profiles)
        {
            if (baseline.Profiles.FirstOrDefault(item => item.ProfileKey == profile.ProfileKey) is { } before)
            {
                failures.AddRange(Worse(profile, before, baseline.NoiseLimit ?? 0));
            }
        }

        return failures;
    }

    // The part that Accept and Check share.
    public static IReadOnlyList<string> Completeness(GradingResult result, IReadOnlyList<LoadedCheckFile> files)
    {
        var failures = new List<string>();
        if (result.Repeats < 3)
        {
            failures.Add($"The result has {result.Repeats} repeats; it needs at least 3.");
        }

        var present = result.Profiles.SelectMany(profile => profile.Samples).Select(sample => sample.Id)
            .ToHashSet(StringComparer.Ordinal);
        var missing = files.SelectMany(file => file.File.Samples).Select(sample => sample.Id)
            .Where(id => !present.Contains(id))
            .ToList();
        if (missing.Count > 0)
        {
            failures.Add($"The result lacks samples: {string.Join(", ", missing)}.");
        }

        if (result.Metrics.GetValueOrDefault("validOutput")?.Value is < 0.95)
        {
            failures.Add("Valid output is below 95%.");
        }

        var rated = files
            .Where(file => file.File.Samples.Any(sample => sample.ExpectedStar is not null))
            .Select(file => file.File.ProfileKey)
            .ToList();
        foreach (var (name, metrics, rates) in result.Profiles
                     .Select(profile => (profile.ProfileKey, profile.Metrics, rated.Contains(profile.ProfileKey)))
                     .Prepend(("All profiles", result.Metrics, rated.Count > 0)))
        {
            failures.AddRange(Metrics.Step1
                .Where(key => (rates || key != StarAgreement) && metrics.GetValueOrDefault(key)?.Value is null)
                .Select(key => $"{name}: the step 1 metric {key} has no value."));
        }

        return failures;
    }

    private static GradingResult? Newest(IReadOnlyList<GradingResult> results, string promptVersion, string modelId) =>
        results
            .Where(result => result.Accepted && !string.IsNullOrWhiteSpace(result.AcceptedBy) && result.AcceptedAt is not null
                && result.PromptVersion == promptVersion && result.ModelId == modelId)
            .MaxBy(result => result.AcceptedAt);

    // Both sides are computed over the samples whose id and hash both hold, from each result's own calls.
    private static IEnumerable<string> Worse(ProfileResult current, ProfileResult baseline, double noise)
    {
        var shared = current.Samples.Select(sample => (sample.Id, sample.Hash))
            .Intersect(baseline.Samples.Select(sample => (sample.Id, sample.Hash)))
            .ToHashSet();

        IReadOnlyDictionary<string, MetricValue> Compute(ProfileResult profile) => Metrics.Compute(
        [
            .. profile.Samples
                .Where(sample => shared.Contains((sample.Id, sample.Hash)))
                .Select(sample => new MetricSample(sample.Id, sample.GroupId, sample.Quality, sample.Calls, profile.Weights)),
        ]);

        var now = Compute(current);
        var before = Compute(baseline);
        foreach (var key in Metrics.Step1.Where(key => key != StarAgreement))
        {
            var (value, threshold, _) = now[key];
            if (value is not { } after || before[key].Value is not { } old)
            {
                if (current.Metrics.GetValueOrDefault(key)?.Pass == false)
                {
                    yield return $"{current.ProfileKey}: {key} fails and has no shared samples to compare.";
                }

                continue;
            }

            // The noise limit is in score points, so it applies to the stability metrics only.
            var worse = key.StartsWith("stability", StringComparison.Ordinal)
                ? after > threshold && after > Math.Round(old + noise, 6)
                : after < threshold && after < old;
            if (worse)
            {
                yield return string.Create(
                    CultureInfo.InvariantCulture,
                    $"{current.ProfileKey}: {key} is {after}, worse than the baseline {old} and the threshold {threshold}.");
            }
        }
    }
}
