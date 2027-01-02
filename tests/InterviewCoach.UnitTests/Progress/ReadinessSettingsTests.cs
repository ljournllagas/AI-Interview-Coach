using System.Text.Json;
using InterviewCoach.UnitTests.GradingChecks;

namespace InterviewCoach.UnitTests.Progress;

public sealed class ReadinessSettingsTests
{
    [Fact]
    public void Production_shows_interview_readiness_and_the_default_stays_off()
    {
        using var settings = JsonDocument.Parse(Read("src", "InterviewCoach.Api", "appsettings.json"));
        var deployed = JsonSerializer.Deserialize<Dictionary<string, string?>>(Read("deploy", "cloudrun.env.json"))!;

        Assert.False(settings.RootElement.GetProperty("Features").GetProperty("InterviewReadiness").GetBoolean());
        Assert.Equal("true", deployed["Features__InterviewReadiness"]);
    }

    private static string Read(params string[] path) => File.ReadAllText(Path.Combine([TempRepo.Real, .. path]));
}
