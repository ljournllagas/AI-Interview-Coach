using System.Text.Json;
using System.Text.RegularExpressions;
using InterviewCoach.Application.KnowledgeChecks;
using InterviewCoach.Infrastructure.KnowledgeChecks;
using InterviewCoach.UnitTests.CareerProfiles;

namespace InterviewCoach.UnitTests.KnowledgeChecks;

public sealed class KnowledgeBankTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Regex OptionReference = new(@"(?i:of the above)|(?i:both) A and\b|(?i:option) [A-D]\b");

    public static TheoryData<string> Profiles =>
        new(Directory.GetFiles(RepoPaths.KnowledgeCheckContent, "*.json")
            .Select(path => Path.GetFileNameWithoutExtension(path))
            .Order(StringComparer.Ordinal));

    [Fact]
    public void A_bad_bank_reports_each_rule()
    {
        var source = new BankSource("Title", "Publisher", "https://example.test/doc");
        var bank = new KnowledgeBank("", 0, "ready",
        [
            new("q-1", "c1", "", ["same", "same", "x", ""], 4, "", source),
            new("q-1", "unknown", "Text", ["the longest option of all", "b", "c", "All of the above"], 0, "See option B.",
                source with { Url = "https://example.test/other" }),
        ]);

        var problems = Problems(bank, ["c1"], ["https://example.test/doc"]);

        foreach (var rule in new[] { "R2", "R3", "R5", "R6", "R7", "R8", "R50", "R68" })
        {
            Assert.Contains(problems, problem => problem.StartsWith(rule + " ", StringComparison.Ordinal));
        }
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void Bank_follows_the_rules(string profileKey)
    {
        var bank = Read(profileKey);

        Assert.Equal(profileKey, bank.ProfileKey);
        Assert.Empty(Problems(bank, CompetencyKeys(profileKey), SourceUrls(profileKey)));
    }

    [Theory]
    [MemberData(nameof(Profiles))]
    public void Every_question_has_a_finished_review_line(string profileKey)
    {
        var lines = File.ReadLines(Path.Combine(RepoPaths.KnowledgeCheckReviews, $"{profileKey}.jsonl"))
            .Select(line => JsonSerializer.Deserialize<JsonElement>(line))
            .ToList();

        Assert.Equal(
            Read(profileKey).Questions.Select(question => (question.Id, question.Source.Url)),
            lines.Select(line => (line.GetProperty("id").GetString()!, line.GetProperty("url").GetString()!)));
        Assert.All(lines, line => Assert.Contains(line.GetProperty("verdict").GetString(), new[] { "PASS", "FIXED" }));
        Assert.All(lines, line => Assert.InRange(
            line.GetProperty("quote").GetString()!.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length, 1, 25));
    }

    [Fact]
    public void Question_ids_are_unique_across_banks()
    {
        var ids = Profiles.Select(row => Read(row.Data)).SelectMany(bank => bank.Questions).Select(question => question.Id).ToList();

        Assert.NotEmpty(ids);
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void The_catalog_loads_every_bank_file()
    {
        Assert.Equal(
            Profiles.Select(row => row.Data).Order(StringComparer.Ordinal),
            KnowledgeCheckCatalog.All.Select(bank => bank.ProfileKey).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Every_career_profile_has_a_bank()
    {
        var profiles = Directory.GetDirectories(RepoPaths.CareerProfileContent)
            .Select(path => Path.GetFileName(path)!)
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.Equal(11, profiles.Count);
        Assert.Equal(profiles, Profiles.Select(row => row.Data).Order(StringComparer.Ordinal));
    }

    private static List<string> Problems(
        KnowledgeBank bank, IReadOnlyCollection<string> competencyKeys, IReadOnlyCollection<string> sourceUrls)
    {
        var problems = new List<string>();
        var questions = bank.Questions ?? [];

        if (string.IsNullOrWhiteSpace(bank.ProfileKey) || bank.ReviewStatus is not ("draft" or "reviewed")
            || bank.Version < 1 || questions.Count == 0)
        {
            problems.Add("R2 bank fields");
        }

        if (questions.Count < 95)
        {
            problems.Add($"R5 only {questions.Count} questions");
        }

        foreach (var key in competencyKeys)
        {
            var count = questions.Count(question => question.CompetencyKey == key);
            if (count < 3)
            {
                problems.Add($"R6 {key} has {count} questions");
            }
        }

        problems.AddRange(questions.GroupBy(question => question.Id).Where(group => group.Count() > 1)
            .Select(group => $"R7 repeated id {group.Key}"));

        var longestIsCorrect = 0;
        foreach (var question in questions)
        {
            var options = question.Options ?? [];
            if (new[] { question.Id, question.Text, question.Explanation, question.Source?.Title, question.Source?.Publisher, question.Source?.Url }
                    .Any(string.IsNullOrWhiteSpace)
                || options.Count != 4 || options.Any(string.IsNullOrWhiteSpace)
                || question.CorrectIndex is < 0 or > 3)
            {
                problems.Add($"R3 {question.Id}");
            }

            if (!competencyKeys.Contains(question.CompetencyKey))
            {
                problems.Add($"R6 {question.Id} has the unknown competency {question.CompetencyKey}");
            }

            if (options.Distinct(StringComparer.Ordinal).Count() != options.Count)
            {
                problems.Add($"R7 {question.Id} has equal options");
            }

            if (!sourceUrls.Contains(question.Source?.Url ?? ""))
            {
                problems.Add($"R8 {question.Id} source is not in the prep bank");
            }

            if (options.Append(question.Explanation).Any(text => text is not null && OptionReference.IsMatch(text)))
            {
                problems.Add($"R68 {question.Id} refers to options");
            }

            if (question.CorrectIndex >= 0 && question.CorrectIndex < options.Count
                && options.Where((_, index) => index != question.CorrectIndex)
                    .All(other => (other?.Length ?? 0) < (options[question.CorrectIndex]?.Length ?? 0)))
            {
                longestIsCorrect++;
            }
        }

        if (longestIsCorrect > questions.Count * 0.4)
        {
            problems.Add($"R50 the correct option is the longest in {longestIsCorrect} of {questions.Count}");
        }

        return problems;
    }

    private static KnowledgeBank Read(string profileKey) =>
        JsonSerializer.Deserialize<KnowledgeBank>(
            File.ReadAllText(Path.Combine(RepoPaths.KnowledgeCheckContent, $"{profileKey}.json")), Json)!;

    private static List<string> CompetencyKeys(string profileKey)
    {
        var latest = Directory.GetFiles(Path.Combine(RepoPaths.CareerProfileContent, profileKey), "v*.json")
            .MaxBy(path => int.Parse(Path.GetFileNameWithoutExtension(path)[1..]))!;
        using var document = JsonDocument.Parse(File.ReadAllText(latest));
        return document.RootElement.GetProperty("competencies").EnumerateArray()
            .Select(competency => competency.GetProperty("key").GetString()!)
            .ToList();
    }

    private static HashSet<string> SourceUrls(string profileKey)
    {
        using var document = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(RepoPaths.InterviewPrepContent, $"{profileKey}.json")));
        return document.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("source").GetProperty("url").GetString()!)
            .ToHashSet(StringComparer.Ordinal);
    }
}
