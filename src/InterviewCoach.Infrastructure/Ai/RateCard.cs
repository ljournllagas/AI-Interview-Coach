namespace InterviewCoach.Infrastructure.Ai;

public sealed class RateCardEntry
{
    public decimal InputPerMillionUsd { get; set; }

    public decimal OutputPerMillionUsd { get; set; }
}

public sealed class RateCard(IReadOnlyDictionary<string, RateCardEntry> models, string version)
{
    // Thinking tokens are billed at the output rate (R31).
    public (decimal Usd, string Version) Estimate(
        string modelId,
        long inputTokens,
        long outputTokens,
        long thinkingTokens)
    {
        var usd = models.TryGetValue(modelId, out var entry)
            ? ((inputTokens * entry.InputPerMillionUsd)
                + ((outputTokens + thinkingTokens) * entry.OutputPerMillionUsd)) / 1_000_000m
            : 0m;

        return (usd, version);
    }
}
