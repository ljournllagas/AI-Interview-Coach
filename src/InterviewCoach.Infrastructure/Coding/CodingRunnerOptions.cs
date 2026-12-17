namespace InterviewCoach.Infrastructure.Coding;

public sealed class CodingRunnerOptions
{
    public const int DefaultTimeoutSeconds = 30;
    public const int MinimumPreflightTimeoutSeconds = 30;
    public const int ProbeTimeoutSeconds = 15;

    public string DotnetExecutable { get; set; } = "dotnet";

    public string PythonExecutable { get; set; } = OperatingSystem.IsWindows() ? "python" : "python3";

    public int TimeoutSeconds { get; set; } = DefaultTimeoutSeconds;

    public int PreflightTimeoutSeconds => Math.Max(MinimumPreflightTimeoutSeconds, TimeoutSeconds);

    public static bool IsValidTimeout(int seconds) => seconds is >= 1 and <= 120;
}
