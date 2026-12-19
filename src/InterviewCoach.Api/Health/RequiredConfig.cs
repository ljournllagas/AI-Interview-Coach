namespace InterviewCoach.Api.Health;

public static class RequiredConfig
{
    private static readonly string[] Names =
    [
        "ConnectionStrings:Postgres",
        "App:PublicOrigin",
        "Google:ClientId",
        "Google:ClientSecret",
        "AllowedGoogleEmail",
        "DataProtection:KeyEncryptionKey",
        "Gemini:ApiKey",
        "Gemini:EconomyModelId",
        "Gemini:ReasoningModelId",
        "Gemini:LiveModelId",
        "AiConsent:CurrentVersion",
        "VoiceConsent:CurrentVersion",
        "Gemini:RateCard:Version",
        "AiBudget:FxPhpPerUsd",
        "UserKeyEncryption:ActiveVersion",
        "R2:AccountId",
        "R2:AccessKeyId",
        "R2:SecretAccessKey",
        "R2:Bucket",
    ];

    public static IReadOnlyList<string> Missing(IConfiguration configuration)
    {
        var missing = Names
            .Where(name => string.IsNullOrWhiteSpace(configuration[name]))
            .ToList();

        // appsettings.json ships FxPhpPerUsd as 0, which would price every call at PHP 0.
        if (!missing.Contains("AiBudget:FxPhpPerUsd")
            && !(decimal.TryParse(configuration["AiBudget:FxPhpPerUsd"], System.Globalization.CultureInfo.InvariantCulture, out var fx) && fx > 0))
        {
            missing.Add("AiBudget:FxPhpPerUsd");
        }

        var modelIds = new[]
            {
                configuration["Gemini:EconomyModelId"],
                configuration["Gemini:ReasoningModelId"],
                configuration["Gemini:LiveModelId"],
            }
            .Concat(configuration.GetSection("Gemini:RateCard:Models").GetChildren().Select(model => model.Key))
            .Where(modelId => !string.IsNullOrWhiteSpace(modelId))
            .Distinct();

        foreach (var modelId in modelIds)
        {
            var rates = $"Gemini:RateCard:Models:{modelId}";
            if (string.IsNullOrWhiteSpace(configuration[$"{rates}:InputPerMillionUsd"])
                || string.IsNullOrWhiteSpace(configuration[$"{rates}:OutputPerMillionUsd"]))
            {
                missing.Add(rates);
            }
        }

        if (!missing.Contains("UserKeyEncryption:ActiveVersion"))
        {
            if (!int.TryParse(
                    configuration["UserKeyEncryption:ActiveVersion"],
                    System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out var activeVersion)
                || activeVersion <= 0)
            {
                missing.Add("UserKeyEncryption:ActiveVersion");
            }
            else
            {
                var keyName = $"UserKeyEncryption:Keys:{activeVersion}";
                var encoded = configuration[keyName];
                if (string.IsNullOrWhiteSpace(encoded))
                {
                    missing.Add(keyName);
                }
                else
                {
                    try
                    {
                        if (Convert.FromBase64String(encoded).Length != 32)
                        {
                            missing.Add(keyName);
                        }
                    }
                    catch (FormatException)
                    {
                        missing.Add(keyName);
                    }
                }
            }
        }

        return missing;
    }
}
