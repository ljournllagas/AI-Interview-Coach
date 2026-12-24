using System.Text.Json;

namespace InterviewCoach.Infrastructure.Leaderboards;

public static class BlockedNames
{
    public static IReadOnlySet<string> Words { get; } = Load();

    private static HashSet<string> Load()
    {
        using var stream = typeof(BlockedNames).Assembly
            .GetManifestResourceStream("InterviewCoach.Infrastructure.Leaderboards.blocked-names.json")
            ?? throw new InvalidOperationException("The blocked-name list is not embedded.");
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.GetProperty("words").EnumerateArray()
            .Select(word => word.GetString()!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}
