using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace InterviewCoach.Infrastructure.Glossary;

internal sealed record GlossarySeedCompetency(string ProfileKey, string CompetencyKey);

internal sealed record GlossarySeedEntry(
    string Id,
    string Term,
    IReadOnlyList<string> Aliases,
    string Definition,
    string? Example,
    IReadOnlyList<string> RelatedTermIds,
    IReadOnlyList<GlossarySeedCompetency> RelatedCompetencies,
    IReadOnlyList<string> SourceQuestionIds);

internal sealed record GlossarySeedFile(int Version, IReadOnlyList<GlossarySeedEntry> Entries);

internal static class GlossaryCatalog
{
    private const string ResourcePrefix = "InterviewCoach.Infrastructure.Glossary.GlossarySeeds.";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };
    private static readonly Lazy<IReadOnlyList<GlossarySeedEntry>> Loaded = new(Load);
    private static readonly string[] TopLevelKeys = ["version", "entries"];
    private static readonly string[] EntryRequiredKeys =
    [
        "id",
        "term",
        "aliases",
        "definition",
        "relatedTermIds",
        "relatedCompetencies",
        "sourceQuestionIds",
    ];
    private static readonly string[] EntryAllowedKeys =
    [
        "id",
        "term",
        "aliases",
        "definition",
        "example",
        "relatedTermIds",
        "relatedCompetencies",
        "sourceQuestionIds",
    ];
    private static readonly string[] CompetencyKeys = ["profileKey", "competencyKey"];

    internal static IReadOnlyList<GlossarySeedEntry> All => Loaded.Value;

    internal static IReadOnlyList<GlossarySeedEntry> LoadCatalog(
        IEnumerable<string> resourceNames,
        Func<string, Stream?> openResource)
    {
        var matches = resourceNames
            .Where(name =>
                name.StartsWith(ResourcePrefix, StringComparison.Ordinal)
                && name.EndsWith(".json", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .ToList();

        if (matches.Count == 0)
        {
            throw new InvalidOperationException(
                "Embedded glossary resource 'InterviewCoach.Infrastructure.Glossary.GlossarySeeds.*.json' was not found.");
        }

        if (matches.Count > 1)
        {
            var names = string.Join("', '", matches);
            throw new InvalidOperationException(
                $"Embedded glossary resource matched more than one resource: '{names}'.");
        }

        var name = matches[0];
        string json;
        try
        {
            using var stream = openResource(name) ?? throw new IOException("Resource stream is null.");
            using var reader = new StreamReader(stream, Encoding.UTF8);
            json = reader.ReadToEnd();
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException($"Embedded glossary resource '{name}' could not be read.", exception);
        }

        GlossarySeedFile? file;
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!IsValidRawDocument(document.RootElement))
            {
                throw new InvalidOperationException($"Embedded glossary resource '{name}' is invalid.");
            }

            file = JsonSerializer.Deserialize<GlossarySeedFile>(json, JsonOptions);
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException($"Embedded glossary resource '{name}' is invalid.", exception);
        }

        if (file is null || file.Entries is null || file.Entries.Count == 0)
        {
            throw new InvalidOperationException($"Embedded glossary resource '{name}' is invalid.");
        }

        return file.Entries
            .OrderBy(entry => entry.Term, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.Id, StringComparer.Ordinal)
            .ToList();
    }

    private static IReadOnlyList<GlossarySeedEntry> Load()
    {
        var assembly = typeof(GlossaryCatalog).Assembly;
        return LoadCatalog(assembly.GetManifestResourceNames(), assembly.GetManifestResourceStream);
    }

    private static bool IsValidRawDocument(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var properties = root.EnumerateObject().ToList();
        if (properties.Count != TopLevelKeys.Length
            || properties.Any(property => !TopLevelKeys.Contains(property.Name, StringComparer.Ordinal))
            || properties.Select(property => property.Name).Distinct(StringComparer.Ordinal).Count() != properties.Count)
        {
            return false;
        }

        if (!root.TryGetProperty("version", out var version)
            || version.ValueKind != JsonValueKind.Number
            || !version.TryGetInt32(out var versionNumber)
            || versionNumber != 1)
        {
            return false;
        }

        if (!root.TryGetProperty("entries", out var entries)
            || entries.ValueKind != JsonValueKind.Array
            || entries.GetArrayLength() == 0)
        {
            return false;
        }

        return entries.EnumerateArray().All(IsValidEntry);
    }

    private static bool IsValidEntry(JsonElement entry)
    {
        if (entry.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var properties = entry.EnumerateObject().ToList();
        if (properties.Any(property => !EntryAllowedKeys.Contains(property.Name, StringComparer.Ordinal))
            || properties.Select(property => property.Name).Distinct(StringComparer.Ordinal).Count() != properties.Count
            || EntryRequiredKeys.Any(key => !entry.TryGetProperty(key, out _)))
        {
            return false;
        }

        if (!IsString(entry, "id")
            || !IsString(entry, "term")
            || !IsString(entry, "definition")
            || !IsStringArray(entry, "aliases")
            || !IsStringArray(entry, "relatedTermIds")
            || !IsStringArray(entry, "sourceQuestionIds"))
        {
            return false;
        }

        if (entry.TryGetProperty("example", out var example)
            && example.ValueKind is not (JsonValueKind.Null or JsonValueKind.String))
        {
            return false;
        }

        if (!entry.TryGetProperty("relatedCompetencies", out var competencies)
            || competencies.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (var competency in competencies.EnumerateArray())
        {
            if (competency.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            var competencyProperties = competency.EnumerateObject().ToList();
            if (competencyProperties.Count != CompetencyKeys.Length
                || competencyProperties.Any(property => !CompetencyKeys.Contains(property.Name, StringComparer.Ordinal))
                || competencyProperties.Select(property => property.Name).Distinct(StringComparer.Ordinal).Count() != competencyProperties.Count
                || !IsString(competency, "profileKey")
                || !IsString(competency, "competencyKey"))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String;

    private static bool IsStringArray(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Array
        && value.EnumerateArray().All(item => item.ValueKind == JsonValueKind.String);
}
