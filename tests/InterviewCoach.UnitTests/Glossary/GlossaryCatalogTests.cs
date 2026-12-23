using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Glossary;
using InterviewCoach.Infrastructure.PrepBank;
using InterviewCoach.UnitTests.CareerProfiles;

namespace InterviewCoach.UnitTests.Glossary;

public sealed partial class GlossaryCatalogTests
{
    private const string ResourcePrefix = "InterviewCoach.Infrastructure.Glossary.GlossarySeeds.";
    private static readonly string[] DelimiterChars = ["*", "_", "~", "`", "[", "]", "(", ")", "<", ">", "|", "#", "\\"];
    private static readonly string[] PlaceholderPatterns = ["{{", "}}", "${", "<%", "%>", "example.com"];
    private static readonly string[] SecretValues =
    [
        "-----BEGIN RSA PRIVATE KEY-----",
        "sk-live-abcdefgh1234",
        "AKIAIOSFODNN7EXAMPLE",
        "ghp_abcdefghijklmnopqrstuvwxyz123456",
        "AIzaSyA1234567890123456789012345678901234",
        "password = \"hunter2\"",
        "person@example.org",
    ];

    private static readonly Regex SlugPattern = new("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant);
    private static readonly Regex PlaceholderPattern = new(
        @"\b(?:TBD|TODO|FIXME|TBA|placeholder|lorem|ipsum)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex AllowedTextPattern = new(
        @"^[\p{L}\p{N} .,:\-/+&'""?!%@$=]+$",
        RegexOptions.CultureInvariant);
    private static readonly Regex FuturePattern = new(@"\b(?:will|shall)\b", RegexOptions.CultureInvariant);
    private static readonly Regex PassivePattern = new(
        @"\b(?:am|is|are|was|were|be|been|being|get|gets|got|can be|could be|may be|might be|must be|should be|would be|will be|to be)\s+(?:\w+ly\s+)?(?:\w+ed|done|made|known|given|taken|seen|kept|held|sent|built|split|converted|stored|used|defined|limited|bound|set|put|read|written|drawn|shown|chosen|driven|found|left|told|paid|run|called|considered|supported|required|needed|exposed|recorded|reused|managed|allowed|shared|removed|prevented|issued|enforced|blocked|applied|retained|exfiltrated|downscaled|tokenized|dominated|entailed|declared|redone|caught|spent)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex SecretPattern = new(
        @"-----BEGIN [A-Z ]*PRIVATE KEY-----|\bsk-(live|test|proj)-[A-Za-z0-9]{8,}|\bAKIA[0-9A-Z]{16}\b|\bghp_[A-Za-z0-9]{20,}\b|\bAIza[0-9A-Za-z_-]{20,}\b|\b(password|passwd|api[_-]?key|secret|token)\s*[:=]\s*[""'][^""']{6,}[""']|\b[\w.+-]+@[\w-]+\.[a-z]{2,}\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex[] BannedPatterns =
    [
        new(@"\be\.g\.", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bi\.e\.", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\betc\.", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bleverage\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\butilize\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\brobust\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bseamless(ly)?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bcutting-edge\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bgame[- ]changer\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bdelve\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bdeep[- ]dive\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bsynerg(y|ies)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bworld-class\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bbest-in-class\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bunlock\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bempower\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\belevate\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bin today's\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bat the end of the day\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\blow-hanging\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bmove the needle\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bcircle back\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\btouch base\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bbandwidth\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bparadigm\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bpick up\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bhit the ground running\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bon the same page\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bwin-win\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\bthink outside the box\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        new(@"\b24/7\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
    ];

    [Fact]
    public void Embedded_catalog_loads_entries()
    {
        Assert.NotEmpty(GlossaryCatalog.All);
        Assert.All(GlossaryCatalog.All, entry =>
        {
            Assert.False(string.IsNullOrWhiteSpace(entry.Id));
            Assert.False(string.IsNullOrWhiteSpace(entry.Term));
            Assert.False(string.IsNullOrWhiteSpace(entry.Definition));
            Assert.NotNull(entry.Aliases);
            Assert.NotNull(entry.RelatedTermIds);
            Assert.NotNull(entry.RelatedCompetencies);
            Assert.NotNull(entry.SourceQuestionIds);
        });
    }

    [Fact]
    public void Load_catalog_accepts_single_matching_resource_and_returns_deterministic_order()
    {
        var json = ValidJson(
            Entry("zeta-term", "Zeta", definition: "A short valid definition with enough words for checks."),
            Entry("alpha-term", "alpha", definition: "Another valid definition that follows the same plain rules."));

        var first = GlossaryCatalog.LoadCatalog(
            ["Other.Resource", ResourcePrefix + "glossary.json"],
            _ => new MemoryStream(Encoding.UTF8.GetBytes(json)));
        var second = GlossaryCatalog.LoadCatalog(
            [ResourcePrefix + "glossary.json"],
            _ => new MemoryStream(Encoding.UTF8.GetBytes(json)));

        Assert.Equal(["alpha", "Zeta"], first.Select(entry => entry.Term));
        Assert.Equal(["alpha-term", "zeta-term"], first.Select(entry => entry.Id));
        Assert.Equal(first.Select(entry => entry.Id), second.Select(entry => entry.Id));
    }

    [Fact]
    public void Load_catalog_rejects_missing_resource_with_explicit_message()
    {
        var error = Assert.Throws<InvalidOperationException>(() => GlossaryCatalog.LoadCatalog(
            ["Other.Resource", ResourcePrefix + "other.txt"],
            _ => null));

        Assert.Equal(
            "Embedded glossary resource 'InterviewCoach.Infrastructure.Glossary.GlossarySeeds.*.json' was not found.",
            error.Message);
    }

    [Fact]
    public void Load_catalog_rejects_multiple_resources_with_ordinal_sorted_message()
    {
        string[] names =
        [
            ResourcePrefix + "zeta.json",
            ResourcePrefix + "alpha.json",
            "Other.Resource",
        ];
        var opened = false;

        var error = Assert.Throws<InvalidOperationException>(() => GlossaryCatalog.LoadCatalog(
            names,
            _ =>
            {
                opened = true;
                return null;
            }));

        Assert.False(opened);
        Assert.Equal(
            "Embedded glossary resource matched more than one resource: 'InterviewCoach.Infrastructure.Glossary.GlossarySeeds.alpha.json', 'InterviewCoach.Infrastructure.Glossary.GlossarySeeds.zeta.json'.",
            error.Message);
    }

    [Fact]
    public void Load_catalog_rejects_null_or_throwing_opener_as_unreadable()
    {
        var name = ResourcePrefix + "glossary.json";

        var nullError = Assert.Throws<InvalidOperationException>(() =>
            GlossaryCatalog.LoadCatalog([name], _ => null));
        Assert.Equal($"Embedded glossary resource '{name}' could not be read.", nullError.Message);

        var throwError = Assert.Throws<InvalidOperationException>(() =>
            GlossaryCatalog.LoadCatalog([name], _ => throw new IOException("boom")));
        Assert.Equal($"Embedded glossary resource '{name}' could not be read.", throwError.Message);

        var throwingStreamError = Assert.Throws<InvalidOperationException>(() =>
            GlossaryCatalog.LoadCatalog([name], _ => new ThrowingStream()));
        Assert.Equal($"Embedded glossary resource '{name}' could not be read.", throwingStreamError.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("   ")]
    [InlineData("{\"version\":1,\"entries\":[]}")]
    [InlineData("{\"version\":2,\"entries\":[{\"id\":\"valid-id\",\"term\":\"Term\",\"aliases\":[],\"definition\":\"A valid definition with enough words.\",\"example\":null,\"relatedTermIds\":[],\"relatedCompetencies\":[{\"profileKey\":\"ai-engineer\",\"competencyKey\":\"ai.llm-mechanics\"}],\"sourceQuestionIds\":[\"ai-engineer:ai.llm-mechanics:junior:1\"]}]}")]
    public void Load_catalog_rejects_malformed_empty_or_wrong_version_as_invalid(string json)
    {
        var name = ResourcePrefix + "glossary.json";

        var error = Assert.Throws<InvalidOperationException>(() =>
            GlossaryCatalog.LoadCatalog([name], _ => new MemoryStream(Encoding.UTF8.GetBytes(json))));

        Assert.Equal($"Embedded glossary resource '{name}' is invalid.", error.Message);
    }

    [Theory]
    [InlineData("unknownTop", "1")]
    [InlineData("entries", "[]")]
    public void Raw_json_rejects_unknown_top_level_keys_and_extra_keys(string property, string value)
    {
        var node = JsonNode.Parse(ValidJson(Entry("one-term", "One")))!.AsObject();
        if (property == "unknownTop")
        {
            node["unexpected"] = JsonNode.Parse(value);
        }
        else
        {
            node[property] = JsonNode.Parse(value);
        }

        AssertInvalid(node.ToJsonString());
    }

    [Theory]
    [InlineData("id")]
    [InlineData("term")]
    [InlineData("aliases")]
    [InlineData("definition")]
    [InlineData("relatedTermIds")]
    [InlineData("relatedCompetencies")]
    [InlineData("sourceQuestionIds")]
    public void Raw_json_rejects_missing_required_entry_keys(string key)
    {
        var node = JsonNode.Parse(ValidJson(Entry("one-term", "One")))!.AsObject();
        node["entries"]![0]!.AsObject().Remove(key);

        AssertInvalid(node.ToJsonString());
    }

    [Fact]
    public void Raw_json_rejects_unknown_entry_keys_and_bad_nested_keys()
    {
        var withUnknown = JsonNode.Parse(ValidJson(Entry("one-term", "One")))!.AsObject();
        withUnknown["entries"]![0]!.AsObject()["unexpected"] = true;
        AssertInvalid(withUnknown.ToJsonString());

        var withBadCompetencyKey = JsonNode.Parse(ValidJson(Entry("one-term", "One")))!.AsObject();
        var competency = withBadCompetencyKey["entries"]![0]!["relatedCompetencies"]![0]!.AsObject();
        competency["unexpected"] = "x";
        AssertInvalid(withBadCompetencyKey.ToJsonString());

        var missingCompetencyKey = JsonNode.Parse(ValidJson(Entry("one-term", "One")))!.AsObject();
        missingCompetencyKey["entries"]![0]!["relatedCompetencies"]![0]!.AsObject().Remove("profileKey");
        AssertInvalid(missingCompetencyKey.ToJsonString());

        var badArray = JsonNode.Parse(ValidJson(Entry("one-term", "One")))!.AsObject();
        badArray["entries"]![0]!["aliases"] = "not-an-array";
        AssertInvalid(badArray.ToJsonString());
    }

    [Fact]
    public void Raw_content_has_exact_schema_keys_and_valid_shapes()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(RepoPaths.GlossaryContent));
        var root = document.RootElement;
        Assert.Equal(JsonValueKind.Object, root.ValueKind);
        Assert.Equal(["entries", "version"], root.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.Equal(1, root.GetProperty("version").GetInt32());
        var entries = root.GetProperty("entries");
        Assert.Equal(JsonValueKind.Array, entries.ValueKind);
        Assert.True(entries.GetArrayLength() > 0);

        foreach (var entry in entries.EnumerateArray())
        {
            var names = entry.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal);
            Assert.Equal(
                ["aliases", "definition", "example", "id", "relatedCompetencies", "relatedTermIds", "sourceQuestionIds", "term"],
                names);
            Assert.Equal(JsonValueKind.String, entry.GetProperty("id").ValueKind);
            Assert.Equal(JsonValueKind.String, entry.GetProperty("term").ValueKind);
            Assert.Equal(JsonValueKind.String, entry.GetProperty("definition").ValueKind);
            var example = entry.GetProperty("example");
            Assert.True(example.ValueKind is JsonValueKind.String or JsonValueKind.Null);
            Assert.Equal(JsonValueKind.Array, entry.GetProperty("aliases").ValueKind);
            Assert.Equal(JsonValueKind.Array, entry.GetProperty("relatedTermIds").ValueKind);
            Assert.Equal(JsonValueKind.Array, entry.GetProperty("sourceQuestionIds").ValueKind);
            Assert.Equal(JsonValueKind.Array, entry.GetProperty("relatedCompetencies").ValueKind);
            foreach (var related in entry.GetProperty("relatedCompetencies").EnumerateArray())
            {
                Assert.Equal(
                    ["competencyKey", "profileKey"],
                    related.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
            }
        }
    }

    [Fact]
    public void Catalog_entries_preserve_stored_array_order()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(RepoPaths.GlossaryContent));
        var byId = document.RootElement.GetProperty("entries").EnumerateArray().ToDictionary(
            entry => entry.GetProperty("id").GetString()!,
            entry => entry,
            StringComparer.Ordinal);
        var catalog = GlossaryCatalog.All.ToDictionary(entry => entry.Id, StringComparer.Ordinal);
        Assert.Equal(byId.Count, catalog.Count);

        foreach (var (id, raw) in byId)
        {
            var entry = catalog[id];
            Assert.Equal(
                raw.GetProperty("aliases").EnumerateArray().Select(item => item.GetString()!).ToList(),
                entry.Aliases);
            Assert.Equal(
                raw.GetProperty("relatedTermIds").EnumerateArray().Select(item => item.GetString()!).ToList(),
                entry.RelatedTermIds);
            Assert.Equal(
                raw.GetProperty("relatedCompetencies").EnumerateArray()
                    .Select(item => (item.GetProperty("profileKey").GetString()!, item.GetProperty("competencyKey").GetString()!))
                    .ToList(),
                entry.RelatedCompetencies.Select(item => (item.ProfileKey, item.CompetencyKey)).ToList());
            Assert.Equal(
                raw.GetProperty("sourceQuestionIds").EnumerateArray().Select(item => item.GetString()!).ToList(),
                entry.SourceQuestionIds);
        }
    }

    [Fact]
    public void Content_follows_schema_uniqueness_and_link_rules()
    {
        var entries = ReadRawEntries();
        var errors = new List<string>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var surfaces = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var latest = LatestProfiles();
        var prepItems = PrepBankCatalog.All
            .SelectMany(bank => bank.Items.Select(item => (bank.ProfileKey, item)))
            .ToDictionary(pair => pair.item.Id, pair => pair, StringComparer.Ordinal);

        foreach (var entry in entries)
        {
            var id = entry.GetProperty("id").GetString() ?? "";
            var term = entry.GetProperty("term").GetString() ?? "";
            var definition = entry.GetProperty("definition").GetString() ?? "";
            var example = entry.GetProperty("example");
            if (!SlugPattern.IsMatch(id) || id.Length is < 2 or > 64)
            {
                errors.Add($"{id}: invalid id");
            }

            if (!ids.Add(id))
            {
                errors.Add($"{id}: duplicate id");
            }

            ValidateGlossaryText($"{id} term", term, errors);
            AddSurface(surfaces, term, id, errors);

            var aliases = entry.GetProperty("aliases").EnumerateArray().Select(item => item.GetString() ?? "").ToList();
            Assert.InRange(aliases.Count, 0, 6);
            ValidateAliasesAgainstTerm(id, term, aliases, errors);
            foreach (var alias in aliases)
            {
                ValidateGlossaryText($"{id} alias", alias, errors);
                AddSurface(surfaces, alias, id, errors);
            }

            Assert.True(aliases.Distinct(StringComparer.OrdinalIgnoreCase).Count() == aliases.Count, $"{id}: duplicate alias");

            ValidateGlossaryProse($"{id} definition", definition, 20, 320, 1, 3, errors);
            if (example.ValueKind == JsonValueKind.String)
            {
                ValidateGlossaryProse($"{id} example", example.GetString(), 20, 240, 1, 2, errors);
            }
            else
            {
                Assert.Equal(JsonValueKind.Null, example.ValueKind);
            }

            var relatedTermIds = entry.GetProperty("relatedTermIds").EnumerateArray().Select(item => item.GetString() ?? "").ToList();
            Assert.InRange(relatedTermIds.Count, 0, 6);
            Assert.Equal(relatedTermIds.Count, relatedTermIds.Distinct(StringComparer.Ordinal).Count());
            foreach (var relatedId in relatedTermIds)
            {
                Assert.NotEqual(id, relatedId);
            }

            var relatedCompetencies = entry.GetProperty("relatedCompetencies").EnumerateArray()
                .Select(item => (ProfileKey: item.GetProperty("profileKey").GetString()!, CompetencyKey: item.GetProperty("competencyKey").GetString()!))
                .ToList();
            Assert.InRange(relatedCompetencies.Count, 1, 6);
            Assert.Equal(relatedCompetencies.Count, relatedCompetencies.Distinct().Count());
            foreach (var (profileKey, competencyKey) in relatedCompetencies)
            {
                Assert.True(latest.ContainsKey(profileKey), $"{id}: unknown profile {profileKey}");
                Assert.True(
                    latest[profileKey].Competencies.Any(competency => competency.Key == competencyKey),
                    $"{id}: unknown competency {profileKey}/{competencyKey}");
            }

            var sourceQuestionIds = entry.GetProperty("sourceQuestionIds").EnumerateArray().Select(item => item.GetString() ?? "").ToList();
            Assert.InRange(sourceQuestionIds.Count, 1, 3);
            Assert.Equal(sourceQuestionIds.Count, sourceQuestionIds.Distinct(StringComparer.Ordinal).Count());
            foreach (var sourceId in sourceQuestionIds)
            {
                Assert.True(prepItems.TryGetValue(sourceId, out var item), $"{id}: unknown source question {sourceId}");
                Assert.Equal(sourceId, item.item.Id);
                Assert.True(
                    relatedCompetencies.Contains((item.ProfileKey, item.item.CompetencyKey)),
                    $"{id}: source question {sourceId} is outside related competencies");
            }
        }

        foreach (var entry in entries)
        {
            var id = entry.GetProperty("id").GetString()!;
            foreach (var relatedId in entry.GetProperty("relatedTermIds").EnumerateArray().Select(item => item.GetString()!))
            {
                Assert.True(ids.Contains(relatedId), $"{id}: unknown related term {relatedId}");
            }
        }

        Assert.Empty(errors);
    }

    [Fact]
    public void Every_entry_passes_pinned_plain_text_and_prose_rules()
    {
        var errors = new List<string>();
        foreach (var entry in ReadRawEntries())
        {
            var id = entry.GetProperty("id").GetString()!;
            ValidateGlossaryText($"{id} term", entry.GetProperty("term").GetString(), errors);
            foreach (var alias in entry.GetProperty("aliases").EnumerateArray())
            {
                ValidateGlossaryText($"{id} alias", alias.GetString(), errors);
            }

            ValidateGlossaryProse($"{id} definition", entry.GetProperty("definition").GetString(), 20, 320, 1, 3, errors);
            var example = entry.GetProperty("example");
            if (example.ValueKind == JsonValueKind.String)
            {
                ValidateGlossaryProse($"{id} example", example.GetString(), 20, 240, 1, 2, errors);
            }
        }

        Assert.Empty(errors);
    }

    public static TheoryData<string> DelimiterCases()
    {
        var data = new TheoryData<string>();
        foreach (var delimiter in DelimiterChars)
        {
            data.Add($"alpha {delimiter} beta");
            data.Add($"{delimiter}alpha");
        }

        return data;
    }

    [Theory]
    [InlineData("Retrieval and search", "retrieval and search")]
    [InlineData("Retrieval and search", "RETRIEVAL AND SEARCH")]
    [InlineData("Retrieval and search", "Retrieval and search")]
    public void Aliases_must_not_repeat_the_entry_term_ignoring_case(string term, string alias)
    {
        var errors = new List<string>();

        ValidateAliasesAgainstTerm("entry", term, [alias], errors);

        Assert.NotEmpty(errors);
    }

    [Theory]
    [MemberData(nameof(DelimiterCases))]
    public void Glossary_text_rejects_every_delimiter_character(string text)
    {
        var errors = new List<string>();

        ValidateGlossaryText("term", text, errors);

        Assert.NotEmpty(errors);
    }

    [Theory]
    [InlineData("TBD")]
    [InlineData("todo")]
    [InlineData("FIXME")]
    [InlineData("TBA")]
    [InlineData("Placeholder")]
    [InlineData("lorem")]
    [InlineData("IPSUM")]
    public void Glossary_text_rejects_placeholder_tokens(string token)
    {
        var errors = new List<string>();

        ValidateGlossaryText("term", $"Valid {token} term", errors);

        Assert.NotEmpty(errors);
    }

    [Theory]
    [InlineData("This is {{ bad")]
    [InlineData("This is }} bad")]
    [InlineData("This is ${ bad")]
    [InlineData("This is <% bad")]
    [InlineData("This is %> bad")]
    [InlineData("Contact example.com for details")]
    public void Glossary_text_rejects_placeholder_patterns(string text)
    {
        var errors = new List<string>();

        ValidateGlossaryText("term", text, errors);

        Assert.NotEmpty(errors);
    }

    [Theory]
    [MemberData(nameof(SecretCases))]
    public void Glossary_text_rejects_secret_patterns(string text)
    {
        var errors = new List<string>();

        ValidateGlossaryText("term", text, errors);

        Assert.NotEmpty(errors);
    }

    public static TheoryData<string> SecretCases() => new(SecretValues);

    [Theory]
    [InlineData(" leading space")]
    [InlineData("trailing space ")]
    [InlineData("line\nbreak")]
    [InlineData("carriage\rreturn")]
    [InlineData("tab\tchar")]
    [InlineData("zero\u200bwidth")]
    [InlineData("soft\u00adhyphen")]
    public void Glossary_text_rejects_untrimmed_newline_and_control_or_format_characters(string text)
    {
        var errors = new List<string>();

        ValidateGlossaryText("term", text, errors);

        Assert.NotEmpty(errors);
    }

    [Theory]
    [InlineData("ASP.NET")]
    [InlineData("CI/CD")]
    [InlineData("read-modify-write")]
    [InlineData("event-driven")]
    [InlineData("N+1 query")]
    [InlineData("API")]
    [InlineData("SQL")]
    [InlineData("HTTP")]
    [InlineData("URL")]
    public void Glossary_text_allows_legitimate_technical_terms(string text)
    {
        var errors = new List<string>();

        ValidateGlossaryText("term", text, errors);

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("alpha-")]
    [InlineData("-alpha")]
    [InlineData("alpha beta?")]
    public void Glossary_text_requires_letter_or_digit_edges(string text)
    {
        var errors = new List<string>();

        ValidateGlossaryText("term", text, errors);

        Assert.NotEmpty(errors);
    }

    [Fact]
    public void Glossary_text_enforces_term_and_alias_bounds()
    {
        var errors = new List<string>();
        ValidateGlossaryText("term", "a", errors);
        ValidateGlossaryText("term", new string('a', 81), errors);
        Assert.Equal(2, errors.Count);
    }

    [Fact]
    public void Glossary_prose_accepts_sample_definition_and_example()
    {
        var errors = new List<string>();

        ValidateGlossaryProse(
            "definition",
            "Repeating the same request has the same effect as sending it once.",
            20,
            320,
            1,
            3,
            errors);
        ValidateGlossaryProse(
            "example",
            "A payment API returns the same result when a retry sends the same idempotency key.",
            20,
            240,
            1,
            2,
            errors);

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("This sentence has far too many words to stay inside the strict twenty word limit for every glossary prose sentence today.")]
    [InlineData("This definition uses a semicolon; split it into two sentences.")]
    [InlineData("This definition will fail because future tense is banned.")]
    [InlineData("This definition shall fail because formal future tense is banned.")]
    [InlineData("The value is stored in a cache for later reads.")]
    [InlineData("This definition has a filler phrase such as leverage here.")]
    [InlineData("this sentence starts with a lowercase letter and should fail.")]
    public void Glossary_prose_rejects_word_bans_readability_and_lowercase_start(string text)
    {
        var errors = new List<string>();

        ValidateGlossaryProse("definition", text, 20, 320, 1, 3, errors);

        Assert.NotEmpty(errors);
    }

    [Theory]
    [InlineData("First sentence here. Second sentence here. Third sentence here. Fourth sentence here.")]
    public void Glossary_prose_rejects_too_many_sentences(string text)
    {
        var errors = new List<string>();

        ValidateGlossaryProse("definition", text, 20, 320, 1, 3, errors);

        Assert.NotEmpty(errors);
    }

    [Fact]
    public void Glossary_prose_allows_acronyms_without_expansion()
    {
        var errors = new List<string>();

        ValidateGlossaryProse(
            "definition",
            "An HTTP API returns a JSON payload through a URL and uses SQL for storage.",
            20,
            320,
            1,
            3,
            errors);

        Assert.Empty(errors);
    }

    [Fact]
    public void Catalog_covers_every_latest_published_profile_and_competency()
    {
        var latest = LatestProfiles();
        Assert.Equal(11, latest.Count);
        Assert.Equal(240, latest.Values.Sum(profile => profile.Competencies.Count));
        var entries = ReadRawEntries();
        Assert.All(entries, entry =>
        {
            Assert.True(entry.GetProperty("relatedCompetencies").GetArrayLength() >= 1);
            Assert.True(entry.GetProperty("sourceQuestionIds").GetArrayLength() >= 1);
        });

        var covered = entries
            .SelectMany(entry => entry.GetProperty("relatedCompetencies").EnumerateArray()
                .Select(item => (profileKey: item.GetProperty("profileKey").GetString()!, competencyKey: item.GetProperty("competencyKey").GetString()!)))
            .ToHashSet();

        foreach (var (profileKey, profile) in latest)
        {
            Assert.Contains(covered, pair => pair.profileKey == profileKey);
            var competencyKeys = profile.Competencies.Select(competency => competency.Key).ToList();
            var missing = competencyKeys.Where(key => !covered.Contains((profileKey, key))).ToList();
            Assert.True(missing.Count == 0, $"{profileKey} uncovered competencies: {string.Join(", ", missing)}");
        }
    }

    private static Dictionary<string, CareerProfileVersionFile> LatestProfiles()
    {
        var content = CareerProfileContentLoader.Load(RepoPaths.CareerProfileContent);
        Assert.Empty(content.Violations);
        return content.Files
            .GroupBy(file => file.Content.ProfileKey, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.OrderBy(file => file.Content.Version).Last().Content,
                StringComparer.Ordinal);
    }

    private static List<JsonElement> ReadRawEntries()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(RepoPaths.GlossaryContent));
        return document.RootElement.GetProperty("entries").EnumerateArray()
            .Select(element => element.Clone())
            .ToList();
    }

    private static void ValidateAliasesAgainstTerm(
        string id,
        string term,
        IReadOnlyList<string> aliases,
        List<string> errors)
    {
        foreach (var alias in aliases)
        {
            if (string.Equals(alias, term, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"{id}: alias '{alias}' must differ from the term '{term}'");
            }
        }
    }

    private static void AddSurface(Dictionary<string, string> surfaces, string surface, string id, List<string> errors)
    {
        var key = surface.ToLowerInvariant();
        if (surfaces.TryGetValue(key, out var existing) && existing != id)
        {
            errors.Add($"{id}: duplicate term or alias '{surface}' already used by {existing}");
        }
        else
        {
            surfaces[key] = id;
        }
    }

    private static void AssertInvalid(string json)
    {
        var name = ResourcePrefix + "glossary.json";
        var error = Assert.Throws<InvalidOperationException>(() =>
            GlossaryCatalog.LoadCatalog([name], _ => new MemoryStream(Encoding.UTF8.GetBytes(json))));
        Assert.Equal($"Embedded glossary resource '{name}' is invalid.", error.Message);
    }

    private static string ValidJson(params string[] entries) =>
        $"{{\"version\":1,\"entries\":[{string.Join(",", entries)}]}}";

    private static string Entry(
        string id,
        string term,
        string definition = "A short valid definition with enough words for checks.",
        string[]? aliases = null) =>
        JsonSerializer.Serialize(new
        {
            id,
            term,
            aliases = aliases ?? [],
            definition,
            example = (string?)null,
            relatedTermIds = Array.Empty<string>(),
            relatedCompetencies = new[] { new { profileKey = "ai-engineer", competencyKey = "ai.llm-mechanics" } },
            sourceQuestionIds = new[] { "ai-engineer:ai.llm-mechanics:junior:1" },
        });

    private static void ValidateGlossaryText(string label, string? text, List<string> errors)
    {
        if (string.IsNullOrEmpty(text))
        {
            errors.Add($"{label}: empty text");
            return;
        }

        if (text != text.Trim())
        {
            errors.Add($"{label}: text is not trimmed");
        }

        if (text.Contains('\r') || text.Contains('\n'))
        {
            errors.Add($"{label}: text must be a single line");
        }

        foreach (var rune in text.EnumerateRunes())
        {
            var category = Rune.GetUnicodeCategory(rune);
            if (category is UnicodeCategory.Control or UnicodeCategory.Format)
            {
                errors.Add($"{label}: text contains a control or format character");
                break;
            }
        }

        if (DelimiterChars.Any(delimiter => text.Contains(delimiter, StringComparison.Ordinal)))
        {
            errors.Add($"{label}: text contains a rejected delimiter character");
        }

        if (PlaceholderPattern.IsMatch(text))
        {
            errors.Add($"{label}: text contains a placeholder token");
        }

        foreach (var pattern in PlaceholderPatterns)
        {
            if (text.Contains(pattern, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"{label}: text contains a rejected placeholder pattern");
                break;
            }
        }

        if (SecretPattern.IsMatch(text))
        {
            errors.Add($"{label}: text looks like a secret or personal data");
        }

        if (!AllowedTextPattern.IsMatch(text))
        {
            errors.Add($"{label}: text contains an unsupported character");
        }

        if (text.Length is < 2 or > 80)
        {
            errors.Add($"{label}: text length must be between 2 and 80");
        }

        if (!IsLetterOrDigit(text[0]) || !IsLetterOrDigit(text[^1]))
        {
            errors.Add($"{label}: text must begin and end with a letter or digit");
        }
    }

    private static void ValidateGlossaryProse(
        string label,
        string? text,
        int minLength,
        int maxLength,
        int minSentences,
        int maxSentences,
        List<string> errors)
    {
        if (string.IsNullOrEmpty(text))
        {
            errors.Add($"{label}: empty text");
            return;
        }

        if (text != text.Trim())
        {
            errors.Add($"{label}: text is not trimmed");
        }

        if (text.Contains('\r') || text.Contains('\n'))
        {
            errors.Add($"{label}: text must be a single line");
        }

        foreach (var rune in text.EnumerateRunes())
        {
            var category = Rune.GetUnicodeCategory(rune);
            if (category is UnicodeCategory.Control or UnicodeCategory.Format)
            {
                errors.Add($"{label}: text contains a control or format character");
                break;
            }
        }

        if (DelimiterChars.Any(delimiter => text.Contains(delimiter, StringComparison.Ordinal)))
        {
            errors.Add($"{label}: text contains a rejected delimiter character");
        }

        if (PlaceholderPattern.IsMatch(text))
        {
            errors.Add($"{label}: text contains a placeholder token");
        }

        foreach (var pattern in PlaceholderPatterns)
        {
            if (text.Contains(pattern, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"{label}: text contains a rejected placeholder pattern");
                break;
            }
        }

        if (SecretPattern.IsMatch(text))
        {
            errors.Add($"{label}: text looks like a secret or personal data");
        }

        if (!AllowedTextPattern.IsMatch(text))
        {
            errors.Add($"{label}: text contains an unsupported character");
        }

        if (text.Length < minLength || text.Length > maxLength)
        {
            errors.Add($"{label}: text length must be between {minLength} and {maxLength}");
        }

        var sentences = SplitSentences(text);
        if (sentences.Count < minSentences || sentences.Count > maxSentences)
        {
            errors.Add($"{label}: sentence count must be between {minSentences} and {maxSentences}");
        }

        foreach (var sentence in sentences)
        {
            var count = WordCount(sentence);
            if (count is < 1 or > 20)
            {
                errors.Add($"{label}: sentence has {count} words");
            }
        }

        foreach (var pattern in BannedPatterns)
        {
            if (pattern.IsMatch(text))
            {
                errors.Add($"{label}: banned word or phrase");
            }
        }

        if (text.Contains(';'))
        {
            errors.Add($"{label}: semicolon joins two ideas");
        }

        if (FuturePattern.IsMatch(text))
        {
            errors.Add($"{label}: avoid future tense will or shall");
        }

        if (PassivePattern.IsMatch(text))
        {
            errors.Add($"{label}: passive voice detected");
        }

        if (Regex.IsMatch(text, @"\([^()\n]*\([^()\n]*\)[^()\n]*\)", RegexOptions.CultureInvariant))
        {
            errors.Add($"{label}: nested parentheses");
        }

        foreach (var sentence in sentences)
        {
            var trimmed = sentence.TrimStart('*', '_', '`', ' ');
            if (trimmed.Length > 0 && char.IsLower(trimmed[0]))
            {
                errors.Add($"{label}: sentence starts with a lowercase letter");
            }
        }
    }

    private static bool IsLetterOrDigit(char value) =>
        Rune.TryCreate(value, out var rune)
            ? Rune.IsLetterOrDigit(rune)
            : char.IsLetterOrDigit(value);

    private static List<string> SplitSentences(string text)
    {
        var normalized = Regex.Replace(text.Replace("**", "", StringComparison.Ordinal).Replace("__", "", StringComparison.Ordinal), @"\s+", " ").Trim();
        if (normalized.Length == 0)
        {
            return [];
        }

        return Regex.Split(normalized, @"(?<=[.!?])\s+", RegexOptions.CultureInvariant)
            .Select(sentence => sentence.Trim())
            .Where(sentence => sentence.Length > 0)
            .ToList();
    }

    private static int WordCount(string sentence) =>
        sentence.Replace("`", "", StringComparison.Ordinal)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Count(word => word.Any(character => character is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9')));

    private sealed class ThrowingStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new IOException("boom");
        public override long Position { get => 0; set => throw new NotSupportedException(); }
        public override void Flush() => throw new IOException("boom");
        public override int Read(byte[] buffer, int offset, int count) => throw new IOException("boom");
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
