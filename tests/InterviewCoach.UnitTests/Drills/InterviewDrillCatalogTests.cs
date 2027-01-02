using System.Text.RegularExpressions;
using InterviewCoach.Infrastructure.Drills;
using InterviewCoach.UnitTests.CareerProfiles;

namespace InterviewCoach.UnitTests.Drills;

public sealed partial class InterviewDrillCatalogTests
{
    private const string UpdateBothCatalogs =
        "Update web/src/lib/drills/interview-drills.ts and InterviewDrillCatalog together (including titles).";

    [GeneratedRegex("""^  "([a-z0-9-]+)": \[$""")]
    private static partial Regex ProfileBlockPattern();

    [GeneratedRegex("""^      id: "([a-z0-9-]+)",$""")]
    private static partial Regex DrillIdPattern();

    [GeneratedRegex("""^      title: "(.+)",$""")]
    private static partial Regex TitlePattern();

    [GeneratedRegex("""^      competencyKey: "([a-z0-9.-]+)",$""")]
    private static partial Regex CompetencyKeyPattern();

    [Fact]
    public void Catalog_has_expected_unique_entries_across_every_profile()
    {
        Assert.True(InterviewDrillCatalog.Entries.Count == 253,
            $"Expected 253 drill catalog entries but found {InterviewDrillCatalog.Entries.Count}. {UpdateBothCatalogs}");
        Assert.True(
            InterviewDrillCatalog.Entries.Select(entry => entry.ProfileKey).Distinct(StringComparer.Ordinal).Count() == 11,
            $"Expected 11 profiles in the drill catalog. {UpdateBothCatalogs}");
        Assert.True(
            InterviewDrillCatalog.Entries.Select(entry => entry.DrillId).Distinct(StringComparer.Ordinal).Count() == 253,
            $"Drill ids must be unique across the catalog. {UpdateBothCatalogs}");
        Assert.True(
            InterviewDrillCatalog.Entries
                .Select(entry => (entry.ProfileKey, entry.DrillId))
                .Distinct()
                .Count() == 253,
            $"Profile key and drill id pairs must be unique. {UpdateBothCatalogs}");
    }

    [Fact]
    public void Every_profile_key_exists_in_published_content()
    {
        foreach (var profileKey in InterviewDrillCatalog.Entries
                     .Select(entry => entry.ProfileKey)
                     .Distinct(StringComparer.Ordinal))
        {
            Assert.True(
                Directory.Exists(Path.Combine(RepoPaths.CareerProfileContent, profileKey)),
                $"Profile '{profileKey}' has no content directory under content/career-profiles. {UpdateBothCatalogs}");
        }
    }

    [Fact]
    public void Lookups_match_catalog_entries()
    {
        foreach (var entry in InterviewDrillCatalog.Entries)
        {
            Assert.True(InterviewDrillCatalog.HasProfile(entry.ProfileKey));
            Assert.Equal(entry, InterviewDrillCatalog.Find(entry.ProfileKey, entry.DrillId));
        }

        Assert.False(InterviewDrillCatalog.HasProfile("unknown-profile"));
        Assert.Null(InterviewDrillCatalog.Find("ai-engineer", "unknown-drill"));
        Assert.Null(InterviewDrillCatalog.Find("unknown-profile", "ai-rag-retrieval-quality"));
    }

    [Fact]
    public void Catalog_matches_the_web_interview_drills_exactly()
    {
        var profiles = new List<string>();
        var parsed = new List<InterviewDrillCatalogEntry>();
        var parsedTitles = new List<string>();
        string? profileKey = null;
        string? pendingDrillId = null;
        string? pendingTitle = null;

        foreach (var line in File.ReadAllLines(RepoPaths.InterviewDrillsSource))
        {
            var profileMatch = ProfileBlockPattern().Match(line);
            if (profileMatch.Success)
            {
                profileKey = profileMatch.Groups[1].Value;
                profiles.Add(profileKey);
                pendingDrillId = null;
                pendingTitle = null;
                continue;
            }

            var drillMatch = DrillIdPattern().Match(line);
            if (drillMatch.Success)
            {
                pendingDrillId = drillMatch.Groups[1].Value;
                pendingTitle = null;
                continue;
            }

            var titleMatch = TitlePattern().Match(line);
            if (titleMatch.Success)
            {
                pendingTitle = titleMatch.Groups[1].Value;
                continue;
            }

            var competencyMatch = CompetencyKeyPattern().Match(line);
            if (competencyMatch.Success)
            {
                Assert.True(
                    profileKey is not null && pendingDrillId is not null && pendingTitle is not null,
                    $"Found a competencyKey without a profile, drill id and title above it. {UpdateBothCatalogs}");
                var entry = new InterviewDrillCatalogEntry(
                    profileKey!,
                    pendingDrillId!,
                    competencyMatch.Groups[1].Value,
                    pendingTitle!);
                parsed.Add(entry);
                parsedTitles.Add(entry.Title);
                pendingDrillId = null;
                pendingTitle = null;
            }
        }

        Assert.True(profiles.Count == 11,
            $"Expected 11 profile blocks in interview-drills.ts but parsed {profiles.Count}. {UpdateBothCatalogs}");
        Assert.True(profiles.Distinct(StringComparer.Ordinal).Count() == 11,
            $"Profile keys in interview-drills.ts must be unique. {UpdateBothCatalogs}");
        Assert.True(parsed.Count == 253,
            $"Expected 253 drills in interview-drills.ts but parsed {parsed.Count}. {UpdateBothCatalogs}");
        Assert.True(parsed.Select(entry => entry.DrillId).Distinct(StringComparer.Ordinal).Count() == 253,
            $"Drill ids in interview-drills.ts must be unique. {UpdateBothCatalogs}");
        Assert.Equal(
            InterviewDrillCatalog.Entries.Select(entry => entry.Title).ToList(),
            parsedTitles);
        Assert.True(parsed.SequenceEqual(InterviewDrillCatalog.Entries),
            $"InterviewDrillCatalog must match web/src/lib/drills/interview-drills.ts in profile order, drill id, title and competency key. {UpdateBothCatalogs}");
    }
}
