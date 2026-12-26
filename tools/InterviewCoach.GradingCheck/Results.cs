using System.Text.Json;

namespace InterviewCoach.GradingCheck;

// Scores: dimension key -> score, or null when not assessed. Empty when Valid is false.
public sealed record CallScore(bool Valid, IReadOnlyDictionary<string, int?> Scores);

public sealed record MetricValue(double? Value, double Threshold, bool? Pass);

public sealed record SampleResult(string Id, string GroupId, string Quality, string Hash, IReadOnlyList<CallScore> Calls);

public sealed record ProfileResult(
    string ProfileKey, int ProfileVersion, string RubricVersion, IReadOnlyDictionary<string, decimal> Weights,
    bool Provisional, IReadOnlyDictionary<string, MetricValue> Metrics, IReadOnlyList<SampleResult> Samples);

public sealed record TokenUsage(long Input, long Output, long Thinking);

// Ids, numbers and hashes only: this record is committed, so it never holds question, answer or model text.
public sealed record GradingResult(
    string PromptVersion, string ModelId, DateTimeOffset RunAt, int Repeats, int CountedSamples, bool Provisional,
    double? NoiseLimit, IReadOnlyDictionary<string, MetricValue> Metrics, IReadOnlyList<ProfileResult> Profiles,
    TokenUsage Tokens, decimal EstimatedUsd,
    bool Accepted = false, string? AcceptedBy = null, DateTimeOffset? AcceptedAt = null)
{
    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web) { WriteIndented = true };
}
