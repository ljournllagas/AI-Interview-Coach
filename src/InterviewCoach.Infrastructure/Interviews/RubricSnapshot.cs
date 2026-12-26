using System.Text.Json;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Interviews;

// The rubric frozen on the interview's own profile version, never the currently published one (R2/R5).
public sealed record RubricSnapshot(
    string RubricVersion,
    IReadOnlyList<RubricDimension> Dimensions,
    IReadOnlySet<string> CompetencyKeys)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    // The same rubric from a published version file, for checks that have no database.
    public static RubricSnapshot FromContent(CareerProfileVersionFile content) => new(
        content.Rubric.RubricVersion,
        content.Rubric.Dimensions,
        content.Competencies.Select(competency => competency.Key).ToHashSet(StringComparer.Ordinal));

    public static async Task<RubricSnapshot?> LoadAsync(
        AppDbContext db,
        Guid careerProfileVersionId,
        CancellationToken ct)
    {
        var version = await db.CareerProfileVersions
            .AsNoTracking()
            .Include(row => row.Competencies)
            .ThenInclude(competency => competency.Competency)
            .FirstOrDefaultAsync(row => row.Id == careerProfileVersionId, ct);
        if (version is null)
        {
            return null;
        }

        var rubric = JsonSerializer.Deserialize<RubricFile>(version.RubricDefinition, JsonOptions);
        var dimensions = (rubric?.Dimensions ?? [])
            .Where(dimension => !string.IsNullOrWhiteSpace(dimension.Key))
            .Select(dimension => new RubricDimension(
                dimension.Key!,
                dimension.DisplayName ?? dimension.Key!,
                dimension.Weight,
                dimension.EvidenceRequirement ?? string.Empty,
                dimension.Anchors is null
                    ? new Dictionary<string, string>()
                    : new Dictionary<string, string>(dimension.Anchors)))
            .ToList();

        return new RubricSnapshot(
            version.RubricVersion,
            dimensions,
            version.Competencies
                .Select(competency => competency.Competency.CompetencyKey)
                .ToHashSet(StringComparer.Ordinal));
    }

    private sealed record RubricFile(string? RubricVersion, IReadOnlyList<RubricDimensionFile>? Dimensions);

    private sealed record RubricDimensionFile(
        string? Key,
        string? DisplayName,
        decimal Weight,
        string? EvidenceRequirement,
        Dictionary<string, string>? Anchors);
}
