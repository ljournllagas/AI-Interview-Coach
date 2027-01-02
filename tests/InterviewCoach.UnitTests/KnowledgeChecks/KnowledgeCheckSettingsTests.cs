using System.Text.Json;
using InterviewCoach.Application.KnowledgeChecks;
using InterviewCoach.Infrastructure.KnowledgeChecks;
using InterviewCoach.UnitTests.GradingChecks;
using Microsoft.Extensions.Configuration;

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
    public void The_deployed_settings_offer_every_bank_and_do_not_name_the_draft_setting()
    {
        var deployed = JsonSerializer.Deserialize<Dictionary<string, string?>>(Read("deploy", "cloudrun.env.json"))!;
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(deployed.ToDictionary(row => row.Key.Replace("__", ":"), row => row.Value))
            .Build();

        Assert.DoesNotContain(deployed.Keys, key => key.Contains("DraftKnowledgeChecks", StringComparison.OrdinalIgnoreCase));
        Assert.All(KnowledgeCheckCatalog.All, bank => Assert.True(KnowledgeCheckCatalog.IsOffered(configuration, bank), bank.ProfileKey));
    }

    // The setup of production: the draft setting is off.
    [Theory]
    [InlineData("reviewed", "true", true)]
    [InlineData("draft", "true", false)]
    [InlineData("reviewed", "false", false)]
    public void Production_offers_only_a_reviewed_bank(string reviewStatus, string setting, bool offered)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Features:KnowledgeChecks"] = setting })
            .Build();

        Assert.Equal(offered, KnowledgeCheckCatalog.IsOffered(configuration, new KnowledgeBank("x", 1, reviewStatus, [])));
    }

    // The setup of development and e2e: a draft bank shows only when both settings are on.
    [Theory]
    [InlineData("true", "true", true)]
    [InlineData("true", "false", false)]
    [InlineData("false", "true", false)]
    public void A_draft_bank_needs_both_settings(string setting, string draftSetting, bool offered)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Features:KnowledgeChecks"] = setting,
                ["Features:DraftKnowledgeChecks"] = draftSetting,
            })
            .Build();

        Assert.Equal(offered, KnowledgeCheckCatalog.IsOffered(configuration, new KnowledgeBank("x", 1, "draft", [])));
    }

    private static string Read(params string[] path) => File.ReadAllText(Path.Combine([TempRepo.Real, .. path]));
}
