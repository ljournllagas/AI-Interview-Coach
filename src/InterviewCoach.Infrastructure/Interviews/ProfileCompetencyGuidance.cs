using System.Text.Json;

namespace InterviewCoach.Infrastructure.Interviews;

public static class ProfileCompetencyGuidance
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static IReadOnlyDictionary<string, string?> ParseLevelExpectations(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new Dictionary<string, string?>(StringComparer.Ordinal);
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json, JsonOptions);
            if (parsed is null)
            {
                return new Dictionary<string, string?>(StringComparer.Ordinal);
            }

            var expectations = new Dictionary<string, string?>(StringComparer.Ordinal);
            foreach (var (key, value) in parsed)
            {
                expectations[key] = value.ValueKind == JsonValueKind.String
                    ? value.GetString()
                    : null;
            }

            return expectations;
        }
        catch (JsonException)
        {
            return new Dictionary<string, string?>(StringComparer.Ordinal);
        }
    }

    public static string ExpectationFor(
        IReadOnlyDictionary<string, string?>? expectations,
        string? level)
    {
        var key = level?.Trim();
        if (string.IsNullOrEmpty(key) || expectations is null)
        {
            return string.Empty;
        }

        return expectations.TryGetValue(key, out var value) && value is not null
            ? value.Trim()
            : string.Empty;
    }
}
