using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Study;
using InterviewCoach.UnitTests.CareerProfiles;

namespace InterviewCoach.UnitTests.Study;

public sealed class StudyResourceCatalogTests
{
    [Fact]
    public void Every_latest_profile_competency_has_at_least_two_valid_curated_resources()
    {
        var content = CareerProfileContentLoader.Load(RepoPaths.CareerProfileContent);
        Assert.Empty(content.Violations);
        var latest = content.Files
            .GroupBy(file => file.Content.ProfileKey, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.OrderBy(file => file.Content.Version).Last().Content,
                StringComparer.Ordinal);

        Assert.Equal(latest.Count, StudyResourceCatalog.All.Count);
        foreach (var (profileKey, version) in latest)
        {
            var file = StudyResourceCatalog.All.Single(item => item.ProfileKey == profileKey);
            Assert.Equal(version.Version, file.ProfileVersion);
            Assert.Equal(
                version.Competencies.Select(competency => competency.Key).Order(StringComparer.Ordinal),
                file.Competencies.Keys.Order(StringComparer.Ordinal));

            foreach (var competency in version.Competencies)
            {
                var resources = StudyResourceCatalog.ForCompetency(profileKey, competency.Key);
                Assert.True(
                    resources.Count >= 2,
                    $"{profileKey} {competency.Key} has only {resources.Count} resource(s).");
                foreach (var resource in resources)
                {
                    Assert.Contains(resource.Kind, new[] { "knowledge", "community" });
                    Assert.False(string.IsNullOrWhiteSpace(resource.Title));
                    Assert.True(resource.Title.Length <= 200);
                    Assert.False(string.IsNullOrWhiteSpace(resource.Notes));
                    Assert.True(resource.Notes.Length <= 20000);
                    Assert.False(string.IsNullOrWhiteSpace(resource.Url));
                    Assert.True(
                        Uri.TryCreate(resource.Url, UriKind.Absolute, out var parsed)
                        && (parsed.Scheme == Uri.UriSchemeHttp || parsed.Scheme == Uri.UriSchemeHttps),
                        $"{profileKey} {competency.Key} has invalid URL '{resource.Url}'.");
                    Assert.True(resource.Url!.Length <= 2000);
                }

                Assert.Equal(
                    resources.Count,
                    resources.Select(resource => resource.Url).Distinct(StringComparer.OrdinalIgnoreCase).Count());
            }
        }
    }
}
