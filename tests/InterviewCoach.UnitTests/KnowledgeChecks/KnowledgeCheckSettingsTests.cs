using System.Text.Json;
using InterviewCoach.UnitTests.GradingChecks;

namespace InterviewCoach.UnitTests.KnowledgeChecks;

public sealed class KnowledgeCheckSettingsTests
{
    [Theory]
    [InlineData("appsettings.json", false)]
    [InlineData("appsettings.Development.json", true)]
    public void The_app_settings_are_off_in_production_and_on_in_development(string file, bool expected)
    {
        using var settings = JsonDocument.Parse(Read("src", "InterviewCoach.Api", file));
        var features = settings.RootElement.GetProperty("Features");

        Assert.Equal(expected, features.GetProperty("KnowledgeChecks").GetBoolean());
        Assert.Equal(expected, features.GetProperty("DraftKnowledgeChecks").GetBoolean());
    }

    [Fact]
    public void The_e2e_scripts_turn_both_settings_on()
    {
        var bash = Read("scripts", "e2e-up.sh");
        var powerShell = Read("scripts", "e2e-up.ps1");

        foreach (var name in new[] { "KnowledgeChecks", "DraftKnowledgeChecks" })
        {
            Assert.Contains($"Features__{name}=true", bash);
            Assert.Contains($"$env:Features__{name} = \"true\"", powerShell);
        }
    }

    [Fact]
    public void The_deployed_settings_do_not_name_the_feature() =>
        Assert.DoesNotContain("KnowledgeChecks", Read("deploy", "cloudrun.env.json"));

    private static string Read(params string[] path) => File.ReadAllText(Path.Combine([TempRepo.Real, .. path]));
}
