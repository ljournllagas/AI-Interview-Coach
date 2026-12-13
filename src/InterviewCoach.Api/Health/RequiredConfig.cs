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

        return missing;
    }
}
