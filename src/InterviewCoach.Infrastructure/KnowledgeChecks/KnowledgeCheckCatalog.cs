using System.Text.Json;
using InterviewCoach.Application.KnowledgeChecks;
using Microsoft.Extensions.Configuration;

namespace InterviewCoach.Infrastructure.KnowledgeChecks;

public static class KnowledgeCheckCatalog
{
    private const string ResourcePrefix = "InterviewCoach.Infrastructure.KnowledgeChecks.BankSeeds.";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly Lazy<IReadOnlyList<KnowledgeBank>> Loaded = new(Load);

    public static IReadOnlyList<KnowledgeBank> All => Loaded.Value;

    public static KnowledgeBank? ForProfile(string profileKey) =>
        All.FirstOrDefault(bank => bank.ProfileKey == profileKey);

    /// <summary>The settings are read on each call, so a change applies without a restart.</summary>
    public static bool IsOffered(IConfiguration configuration, KnowledgeBank? bank) =>
        bank is not null && IsOn(configuration, "Features:KnowledgeChecks")
        && (bank.ReviewStatus == "reviewed" || IsOn(configuration, "Features:DraftKnowledgeChecks"));

    private static bool IsOn(IConfiguration configuration, string key) =>
        bool.TryParse(configuration[key], out var on) && on;

    private static IReadOnlyList<KnowledgeBank> Load()
    {
        var assembly = typeof(KnowledgeCheckCatalog).Assembly;
        return assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(name =>
            {
                using var stream = assembly.GetManifestResourceStream(name)!;
                return JsonSerializer.Deserialize<KnowledgeBank>(stream, JsonOptions)
                    ?? throw new InvalidOperationException($"Embedded bank '{name}' could not be read.");
            })
            .ToList();
    }
}
