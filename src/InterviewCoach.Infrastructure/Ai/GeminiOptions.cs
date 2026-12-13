namespace InterviewCoach.Infrastructure.Ai;

public sealed class GeminiOptions
{
    public string ApiKey { get; set; } = string.Empty;

    public string ApiVersion { get; set; } = "v1beta";

    public string EconomyModelId { get; set; } = string.Empty;

    public string ReasoningModelId { get; set; } = string.Empty;

    public string LiveModelId { get; set; } = string.Empty;

    public RateCardOptions RateCard { get; set; } = new();
}

public sealed class RateCardOptions
{
    public string Version { get; set; } = string.Empty;

    public Dictionary<string, RateCardEntry> Models { get; set; } = [];
}
