using InterviewCoach.Api.Health;
using Microsoft.Extensions.Configuration;

namespace InterviewCoach.UnitTests.Health;

public sealed class RequiredConfigTests
{
    [Fact]
    public void All_present_is_empty()
    {
        Assert.Empty(RequiredConfig.Missing(Configuration()));
    }

    [Fact]
    public void Missing_model_rate_is_reported()
    {
        var config = Configuration(("Gemini:RateCard:Models:model-a:OutputPerMillionUsd", ""));

        Assert.Equal(["Gemini:RateCard:Models:model-a"], RequiredConfig.Missing(config));
    }

    [Fact]
    public void Missing_live_model_is_reported()
    {
        var config = Configuration(("Gemini:LiveModelId", ""));

        Assert.Contains("Gemini:LiveModelId", RequiredConfig.Missing(config));
    }

    [Fact]
    public void Live_model_without_rate_card_rates_is_reported()
    {
        var config = Configuration(("Gemini:RateCard:Models:model-live:OutputPerMillionUsd", ""));

        Assert.Equal(["Gemini:RateCard:Models:model-live"], RequiredConfig.Missing(config));
    }

    [Fact]
    public void Missing_voice_consent_version_is_reported()
    {
        var config = Configuration(("VoiceConsent:CurrentVersion", ""));

        Assert.Equal(["VoiceConsent:CurrentVersion"], RequiredConfig.Missing(config));
    }

    [Fact]
    public void Optional_auth_not_required()
    {
        var config = Configuration(
            ("Authentication:SlidingExpirationDays", null),
            ("Authentication:AbsoluteExpirationDays", null));

        Assert.Empty(RequiredConfig.Missing(config));
    }

    [Fact]
    public void Zero_fx_rate_is_missing()
    {
        var config = Configuration(("AiBudget:FxPhpPerUsd", "0"));

        Assert.Equal(["AiBudget:FxPhpPerUsd"], RequiredConfig.Missing(config));
    }

    [Fact]
    public void Missing_r2_configuration_is_reported()
    {
        var config = Configuration(
            ("R2:AccountId", ""),
            ("R2:AccessKeyId", ""),
            ("R2:SecretAccessKey", ""),
            ("R2:Bucket", ""));

        Assert.Equal(
            ["R2:AccountId", "R2:AccessKeyId", "R2:SecretAccessKey", "R2:Bucket"],
            RequiredConfig.Missing(config));
    }

    [Fact]
    public void Whitespace_value_is_missing()
    {
        var config = Configuration(("DataProtection:KeyEncryptionKey", "   "));

        Assert.Equal(["DataProtection:KeyEncryptionKey"], RequiredConfig.Missing(config));
    }

    [Fact]
    public void Missing_user_key_encryption_key_is_reported()
    {
        var config = Configuration(("UserKeyEncryption:Keys:1", ""));
        Assert.Equal(["UserKeyEncryption:Keys:1"], RequiredConfig.Missing(config));
    }

    [Fact]
    public void Invalid_user_key_encryption_key_length_is_reported()
    {
        var config = Configuration(("UserKeyEncryption:Keys:1", Convert.ToBase64String(new byte[16])));
        Assert.Equal(["UserKeyEncryption:Keys:1"], RequiredConfig.Missing(config));
    }

    [Fact]
    public void Invalid_user_key_encryption_base64_is_reported()
    {
        var config = Configuration(("UserKeyEncryption:Keys:1", "not-base64!"));
        Assert.Equal(["UserKeyEncryption:Keys:1"], RequiredConfig.Missing(config));
    }

    [Fact]
    public void Missing_or_non_positive_user_key_encryption_active_version_is_reported()
    {
        Assert.Equal(
            ["UserKeyEncryption:ActiveVersion"],
            RequiredConfig.Missing(Configuration(("UserKeyEncryption:ActiveVersion", ""))));
        Assert.Equal(
            ["UserKeyEncryption:ActiveVersion"],
            RequiredConfig.Missing(Configuration(("UserKeyEncryption:ActiveVersion", "0"))));
    }

    private static IConfiguration Configuration(params (string Key, string? Value)[] overrides)
    {
        var values = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postgres"] = "Host=localhost;Database=test;Username=test;Password=test",
            ["App:PublicOrigin"] = "http://localhost:3000",
            ["App:Version"] = "abc123",
            ["Google:ClientId"] = "client-id",
            ["Google:ClientSecret"] = "client-secret",
            ["AllowedGoogleEmail"] = "owner@example.test",
            ["DataProtection:KeyEncryptionKey"] = Convert.ToBase64String(new byte[32]),
            ["UserKeyEncryption:ActiveVersion"] = "1",
            ["UserKeyEncryption:Keys:1"] = Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray()),
            ["Authentication:SlidingExpirationDays"] = "7",
            ["Authentication:AbsoluteExpirationDays"] = "30",
            ["Gemini:ApiKey"] = "gemini-key",
            ["Gemini:EconomyModelId"] = "model-a",
            ["Gemini:ReasoningModelId"] = "model-b",
            ["Gemini:LiveModelId"] = "model-live",
            ["Gemini:RateCard:Models:model-live:InputPerMillionUsd"] = "3",
            ["Gemini:RateCard:Models:model-live:OutputPerMillionUsd"] = "12",
            ["Gemini:RateCard:Version"] = "card-1",
            ["Gemini:RateCard:Models:model-a:InputPerMillionUsd"] = "1",
            ["Gemini:RateCard:Models:model-a:OutputPerMillionUsd"] = "2",
            ["Gemini:RateCard:Models:model-b:InputPerMillionUsd"] = "3",
            ["Gemini:RateCard:Models:model-b:OutputPerMillionUsd"] = "4",
            ["AiBudget:FxPhpPerUsd"] = "56.5",
            ["AiConsent:CurrentVersion"] = "2026-12-22-grounded-explainer",
            ["VoiceConsent:CurrentVersion"] = "2026-12-13",
            ["R2:AccountId"] = "test-account",
            ["R2:AccessKeyId"] = "test-key",
            ["R2:SecretAccessKey"] = "test-secret",
            ["R2:Bucket"] = "test-bucket",
        };

        foreach (var (key, value) in overrides)
        {
            values[key] = value;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }
}

