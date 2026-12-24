using System.Text.Json;
using InterviewCoach.Application.Progress;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.PrepBank;
using InterviewCoach.UnitTests.CareerProfiles;

namespace InterviewCoach.UnitTests.PrepBank;

public sealed class InterviewPrepBankTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly string[] Levels = ["junior", "mid", "senior"];
    private static readonly string[] AllLevels = [.. Levels, "architect"];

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
            Assert.Equal(
                version.Competencies.Count * RequiredLevels(bank.Items.Select(item => item.Level)).Length,
                bank.Items.Count);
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
    public void Every_embedded_item_id_is_a_stable_canonical_review_key()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var count = 0;
        foreach (var bank in PrepBankCatalog.All)
        {
            foreach (var item in bank.Items)
            {
                count++;
                Assert.True(ids.Add(item.Id), item.Id);
                Assert.StartsWith(bank.ProfileKey + ":", item.Id, StringComparison.Ordinal);
                Assert.True(item.Id.Length <= 200, item.Id);
                var segments = item.Id.Split(':');
                Assert.Equal(4, segments.Length);
                Assert.All(segments, segment =>
                {
                    Assert.False(string.IsNullOrEmpty(segment), item.Id);
                    Assert.DoesNotContain(segment, char.IsWhiteSpace);
                });
                Assert.Contains(segments[2], AllLevels);
                Assert.Matches("^[1-9][0-9]*$", segments[3]);
                Assert.True(ReviewQueueRules.IsPrepBankKeySyntax(item.Id), item.Id);
                Assert.True(
                    ReviewQueueRules.TryCanonicalizeItemKey(
                        ReviewQueueRules.SourcePrepBank,
                        item.Id,
                        out var canonical),
                    item.Id);
                Assert.Equal(item.Id, canonical);
            }
        }

        Assert.Equal(764, count);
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
            Assert.Empty(CoverageGaps(
                competencyKeys,
                bank.Items.Select(item => (item.CompetencyKey, item.Level)).ToList()));

            foreach (var item in bank.Items)
            {
                Assert.False(string.IsNullOrWhiteSpace(item.Id));
                Assert.True(itemIds.Add(item.Id), $"Duplicate interview prep item id '{item.Id}'.");
                Assert.Contains(item.CompetencyKey, competencyKeys);
                Assert.Contains(item.Level, AllLevels);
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

    [Fact]
    public void Coverage_requires_architect_questions_for_all_competencies_or_none()
    {
        string[] competencies = ["a", "b"];
        var core = competencies
            .SelectMany(key => Levels.Select(level => (key, level)))
            .ToList();

        Assert.Empty(CoverageGaps(competencies, core));
        Assert.Empty(CoverageGaps(competencies, [.. core, ("a", "architect"), ("b", "architect")]));
        Assert.Equal(["b:architect"], CoverageGaps(competencies, [.. core, ("a", "architect")]));
        Assert.Equal(["a:senior"], CoverageGaps(competencies, core.Where(cell => cell != ("a", "senior")).ToList()));
    }

    private static string[] RequiredLevels(IEnumerable<string> levels) =>
        levels.Contains("architect") ? AllLevels : Levels;

    private static List<string> CoverageGaps(
        IEnumerable<string> competencyKeys,
        IReadOnlyCollection<(string CompetencyKey, string Level)> items)
    {
        var required = RequiredLevels(items.Select(item => item.Level));
        return competencyKeys
            .SelectMany(key => required.Where(level => !items.Contains((key, level))).Select(level => $"{key}:{level}"))
            .ToList();
    }

    [Fact]
    public void Model_answers_follow_plain_language_code_and_diagram_rules()
    {
        var content = CareerProfileContentLoader.Load(RepoPaths.CareerProfileContent);
        Assert.Empty(content.Violations);
        var latest = content.Files
            .GroupBy(file => file.Content.ProfileKey, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.OrderBy(file => file.Content.Version).Last().Content, StringComparer.Ordinal);
        var totalItems = 0;
        var codeItems = 0;
        var diagramItems = 0;

        foreach (var (profileKey, _) in latest.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var path = Path.Combine(RepoPaths.InterviewPrepContent, $"{profileKey}.json");
            var bank = JsonSerializer.Deserialize<PrepBankFile>(File.ReadAllText(path), JsonOptions);
            Assert.NotNull(bank);
            foreach (var item in bank!.Items)
            {
                totalItems++;
                Assert.StartsWith("**Summary.**", item.ModelAnswer, StringComparison.Ordinal);
                var lines = item.ModelAnswer.ReplaceLineEndings("\n").Split('\n');
                var fences = ParseFences(lines);
                var csharp = fences.Count(fence => fence.Language == "csharp");
                var python = fences.Count(fence => fence.Language == "python");
                var mermaid = fences.Where(fence => fence.Language == "mermaid").ToList();
                Assert.True(csharp == python, $"{item.Id} must pair C# ({csharp}) and Python ({python}) examples.");
                Assert.True(csharp > 0 || mermaid.Count > 0, $"{item.Id} must include a C#/Python pair or a Mermaid diagram.");
                if (csharp > 0) codeItems++;
                if (mermaid.Count > 0) diagramItems++;
                foreach (var diagram in mermaid)
                {
                    Assert.True(
                        diagram.Body.Contains("flowchart ", StringComparison.Ordinal)
                            || diagram.Body.Contains("sequenceDiagram", StringComparison.Ordinal),
                        $"{item.Id} Mermaid diagram must use flowchart or sequenceDiagram.");
                    Assert.DoesNotContain("<script", diagram.Body, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("javascript:", diagram.Body, StringComparison.OrdinalIgnoreCase);
                }
                foreach (var snippet in fences.Where(fence => fence.Language is "csharp" or "python"))
                {
                    Assert.DoesNotContain("input(", snippet.Body, StringComparison.Ordinal);
                    Assert.DoesNotContain("Console.ReadLine", snippet.Body, StringComparison.Ordinal);
                    Assert.DoesNotContain("sk-live", snippet.Body, StringComparison.OrdinalIgnoreCase);
                }
                var prose = ProseOutsideFences(lines);
                var proseWithoutInlineCode = System.Text.RegularExpressions.Regex.Replace(prose, "`[^`\\n]*`", " Code ");
                Assert.DoesNotMatch("<[a-zA-Z][^>]*>", proseWithoutInlineCode);
                Assert.DoesNotContain("```", item.RubricSignal, StringComparison.Ordinal);
                Assert.DoesNotMatch("<[a-zA-Z][^>]*>", item.RubricSignal);
                foreach (var sentence in Sentences(prose))
                {
                    Assert.True(
                        WordCount(sentence) <= 20,
                        $"{item.Id} prose sentence has more than 20 words: {sentence}");
                }
                foreach (var sentence in Sentences(item.RubricSignal))
                {
                    Assert.True(
                        WordCount(sentence) <= 20,
                        $"{item.Id} rubric signal sentence has more than 20 words: {sentence}");
                }
            }
        }

        Assert.True(totalItems > 0);
        Assert.True(codeItems > 0, "Expected C#/Python example pairs in the prep bank.");
        Assert.True(diagramItems > 0, "Expected Mermaid diagrams in the prep bank.");
    }

    private static List<(string Language, string Body)> ParseFences(string[] lines)
    {
        var fences = new List<(string Language, string Body)>();
        string? language = null;
        var body = new List<string>();
        foreach (var rawLine in lines)
        {
            if (rawLine.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                if (language is null)
                {
                    language = rawLine.Trim()[3..].Trim().ToLowerInvariant();
                    Assert.Contains(language, new[] { "csharp", "python", "mermaid" });
                    body = [];
                }
                else
                {
                    fences.Add((language, string.Join('\n', body)));
                    language = null;
                }
                continue;
            }
            if (language is not null)
            {
                body.Add(rawLine);
            }
        }
        Assert.Null(language);
        return fences;
    }

    private static string ProseOutsideFences(string[] lines)
    {
        var prose = new List<string>();
        string? language = null;
        foreach (var rawLine in lines)
        {
            if (rawLine.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                language = language is null ? rawLine.Trim()[3..].Trim() : null;
                continue;
            }
            if (language is not null) continue;
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            if (line.StartsWith('|')) continue;
            prose.Add(line.TrimStart('-', '*', '+').TrimStart());
        }
        return string.Join('\n', prose);
    }

    private static IEnumerable<string> Sentences(string text)
    {
        foreach (var line in text.Split('\n'))
        {
            var normalized = System.Text.RegularExpressions.Regex.Replace(line, "`[^`\\n]*`", " Code ");
            normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"\*\*|__|`", string.Empty);
            normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"\s+", " ").Trim();
            if (normalized.Length == 0) continue;
            foreach (var sentence in System.Text.RegularExpressions.Regex.Split(
                         normalized,
                         @"(?<=[.!?])\s+(?=[A-Z0-9""(])"))
            {
                var trimmed = sentence.Trim();
                if (trimmed.Length > 0) yield return trimmed;
            }
        }
    }

    private static int WordCount(string text) =>
        text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Count(token => token.Any(char.IsLetterOrDigit));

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
