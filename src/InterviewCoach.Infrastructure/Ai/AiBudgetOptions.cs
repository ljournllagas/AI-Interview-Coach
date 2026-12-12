namespace InterviewCoach.Infrastructure.Ai;

public sealed class AiBudgetOptions
{
    public int InputTokensPerMinute { get; set; } = 1200;

    public int OutputTokensPerMinute { get; set; } = 300;

    public decimal FxPhpPerUsd { get; set; }
}
