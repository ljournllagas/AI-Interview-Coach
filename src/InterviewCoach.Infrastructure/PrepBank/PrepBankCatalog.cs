using System.Text.Json;
using InterviewCoach.Application.PrepBank;

namespace InterviewCoach.Infrastructure.PrepBank;

internal sealed record PrepBankSeedFile(
    string ProfileKey,
    int ProfileVersion,
    IReadOnlyList<PrepBankSeedItem> Items);

internal sealed record PrepBankSeedItem(
    string Id,
    string CompetencyKey,
    string Level,
    string Question,
    string ModelAnswer,
    string RubricSignal,
    PrepBankSeedSource Source);

internal sealed record PrepBankSeedSource(string Title, string Publisher, string Url);

internal static class PrepBankCatalog
{
    private const string ResourcePrefix = "InterviewCoach.Infrastructure.PrepBank.PrepBankSeeds.";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly Lazy<IReadOnlyDictionary<string, PrepBankSeedFile>> Loaded = new(Load);

    internal static IReadOnlyCollection<PrepBankSeedFile> All => Loaded.Value.Values.ToList();

    public static PrepBankView? Get(string profileKey)
    {
        if (string.IsNullOrWhiteSpace(profileKey)
            || !Loaded.Value.TryGetValue(profileKey, out var file))
        {
            return null;
        }

        return new PrepBankView(
            file.ProfileKey,
            file.ProfileVersion,
            file.Items
                .Select(item => new PrepBankItemView(
                    item.Id,
                    item.CompetencyKey,
                    string.Empty,
                    item.Level,
                    item.Question,
                    item.ModelAnswer,
                    item.RubricSignal,
                    new PrepBankSourceView(item.Source.Title, item.Source.Publisher, item.Source.Url)))
                .ToList());
    }

    private static IReadOnlyDictionary<string, PrepBankSeedFile> Load()
    {
        var assembly = typeof(PrepBankCatalog).Assembly;
        var files = new Dictionary<string, PrepBankSeedFile>(StringComparer.Ordinal);
        foreach (var name in assembly.GetManifestResourceNames().Order(StringComparer.Ordinal))
        {
            if (!name.StartsWith(ResourcePrefix, StringComparison.Ordinal)
                || !name.EndsWith(".json", StringComparison.Ordinal))
            {
                continue;
            }

            using var stream = assembly.GetManifestResourceStream(name)
                ?? throw new InvalidOperationException($"Embedded prep bank '{name}' was not found.");
            var file = JsonSerializer.Deserialize<PrepBankSeedFile>(stream, JsonOptions)
                ?? throw new InvalidOperationException($"Embedded prep bank '{name}' could not be read.");
            files[file.ProfileKey] = file;
        }

        return files;
    }
}
