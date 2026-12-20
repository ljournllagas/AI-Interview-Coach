using System.Text.Json;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.PrepBank;
using InterviewCoach.UnitTests.CareerProfiles;

namespace InterviewCoach.UnitTests.PrepBank;

public sealed class InterviewPrepBankTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly string[] Levels = ["junior", "mid", "senior"];

    [Fact]
    public void Embedded_catalog_serves_every_latest_profile_prep_bank()
    {
        var content = CareerProfileContentLoader.Load(RepoPaths.CareerProfileContent);
        Assert.Empty(content.Violations);
        var latest = content.Files
            .GroupBy(file => file.Content.ProfileKey, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.OrderBy(file => file.Content.Version).Last().Content,
                StringComparer.Ordinal);

        Assert.Equal(latest.Count, PrepBankCatalog.All.Count);
        foreach (var (profileKey, version) in latest)
        {
            var bank = PrepBankCatalog.Get(profileKey);
            Assert.NotNull(bank);
            Assert.Equal(profileKey, bank.ProfileKey);
            Assert.Equal(version.Version, bank.ProfileVersion);
            Assert.Equal(version.Competencies.Count * Levels.Length, bank.Items.Count);
            Assert.All(bank.Items, item =>
            {
                Assert.False(string.IsNullOrWhiteSpace(item.Id));
                Assert.False(string.IsNullOrWhiteSpace(item.Question));
                Assert.False(string.IsNullOrWhiteSpace(item.ModelAnswer));
                Assert.False(string.IsNullOrWhiteSpace(item.RubricSignal));
                Assert.False(string.IsNullOrWhiteSpace(item.Source.Url));
            });
        }

        Assert.Null(PrepBankCatalog.Get("missing-profile"));
    }

    [Fact]
    public void Bank_covers_every_latest_profile_competency_at_junior_mid_and_senior()
    {
        var content = CareerProfileContentLoader.Load(RepoPaths.CareerProfileContent);
        Assert.Empty(content.Violations);
        var latest = content.Files
            .GroupBy(file => file.Content.ProfileKey, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.OrderBy(file => file.Content.Version).Last().Content,
                StringComparer.Ordinal);

        var paths = Directory.GetFiles(RepoPaths.InterviewPrepContent, "*.json");
        Assert.Equal(latest.Count, paths.Length);

        var itemIds = new HashSet<string>(StringComparer.Ordinal);
        var questions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var totalItems = 0;

        foreach (var (profileKey, version) in latest.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var path = Path.Combine(RepoPaths.InterviewPrepContent, $"{profileKey}.json");
            Assert.True(File.Exists(path), $"Missing interview prep bank for {profileKey}.");
            var bank = JsonSerializer.Deserialize<PrepBankFile>(File.ReadAllText(path), JsonOptions);
            Assert.NotNull(bank);
            Assert.Equal(profileKey, bank.ProfileKey);
            Assert.Equal(version.Version, bank.ProfileVersion);
            Assert.NotNull(bank.Items);

            var competencyKeys = version.Competencies.Select(competency => competency.Key).ToList();
            var rubricDimensions = version.Rubric.Dimensions.Select(dimension => dimension.DisplayName).ToList();
            var cells = bank.Items
                .GroupBy(item => (item.CompetencyKey, item.Level))
                .ToDictionary(group => group.Key, group => group.ToList());
            foreach (var competencyKey in competencyKeys)
            {
                foreach (var level in Levels)
                {
                    Assert.True(
                        cells.TryGetValue((competencyKey, level), out var cell) && cell.Count >= 1,
                        $"{profileKey} is missing {level} interview prep questions for {competencyKey}.");
                }
            }

            foreach (var item in bank.Items)
            {
                Assert.False(string.IsNullOrWhiteSpace(item.Id));
                Assert.True(itemIds.Add(item.Id), $"Duplicate interview prep item id '{item.Id}'.");
                Assert.Contains(item.CompetencyKey, competencyKeys);
                Assert.Contains(item.Level, Levels);
                Assert.False(string.IsNullOrWhiteSpace(item.Question));
                Assert.True(item.Question.Length >= 20, $"{item.Id} question is too short.");
                Assert.False(string.IsNullOrWhiteSpace(item.ModelAnswer));
                Assert.True(item.ModelAnswer.Length >= 120, $"{item.Id} model answer is too short.");
                Assert.False(string.IsNullOrWhiteSpace(item.RubricSignal));
                Assert.True(
                    rubricDimensions.Any(dimension => item.RubricSignal.Contains(dimension, StringComparison.OrdinalIgnoreCase)),
                    $"{item.Id} rubric signal does not name a rubric dimension.");
                Assert.NotNull(item.Source);
                Assert.False(string.IsNullOrWhiteSpace(item.Source.Title));
                Assert.False(string.IsNullOrWhiteSpace(item.Source.Publisher));
                Assert.True(
                    Uri.TryCreate(item.Source.Url, UriKind.Absolute, out var parsed)
                    && (parsed.Scheme == Uri.UriSchemeHttp || parsed.Scheme == Uri.UriSchemeHttps),
                    $"{item.Id} has invalid source URL '{item.Source.Url}'.");
                Assert.DoesNotContain("example.com", item.Source.Url, StringComparison.OrdinalIgnoreCase);

                var normalizedQuestion = string.Join(
                    ' ',
                    item.Question.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
                Assert.True(
                    questions.Add(normalizedQuestion),
                    $"Duplicate interview prep question in {item.Id}: {item.Question}");
                totalItems++;
            }
        }

        Assert.True(
            totalItems >= latest.Values.Sum(version => version.Competencies.Count) * Levels.Length,
            $"Expected at least one question per competency-level cell, found {totalItems}.");
    }

    private sealed record PrepBankFile(
        string ProfileKey,
        int ProfileVersion,
        IReadOnlyList<PrepBankItem> Items);

    private sealed record PrepBankItem(
        string Id,
        string CompetencyKey,
        string Level,
        string Question,
        string ModelAnswer,
        string RubricSignal,
        PrepBankSource Source);

    private sealed record PrepBankSource(string Title, string Publisher, string Url);
}
