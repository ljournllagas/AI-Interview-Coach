namespace InterviewCoach.Infrastructure.Ai;

public sealed class AiBudgetOptions
{
    public int InputTokensPerMinute { get; set; } = 1800;

    public int OutputTokensPerMinute { get; set; } = 500;

    public int LiveInputTokensPerMinute { get; set; } = 1500;

    public int LiveOutputTokensPerMinute { get; set; } = 750;

    public decimal FxPhpPerUsd { get; set; }
}
