using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using InterviewCoach.Application.Progress;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.PrepBriefs;
using InterviewCoach.UnitTests.CareerProfiles;

namespace InterviewCoach.UnitTests.PrepBriefs;

public sealed class PrepBriefPromptsTests
{
    private const string BeginData = "----- BEGIN UNTRUSTED DATA -----";

    private const string EndData = "----- END UNTRUSTED DATA -----";

    [Fact]
    public void Operation_id_includes_job_version_and_unique_suffix()
    {
        var versionId = Guid.NewGuid();

        var first = PrepBriefPrompts.OperationId(versionId);
        var second = PrepBriefPrompts.OperationId(versionId);

        Assert.Matches($"^prep-brief:{versionId}:gen:[0-9a-f]{{8}}$", first);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Schema_is_embedded_and_lists_required_fields_and_enums()
    {
        using var schema = JsonDocument.Parse(PrepBriefPrompts.SchemaJson);
        var root = schema.RootElement;

        Assert.Equal(
            ["summary", "requirements", "gaps", "likelyQuestions", "studyActions"],
            root.GetProperty("required").EnumerateArray().Select(item => item.GetString()).ToArray());
        var properties = root.GetProperty("properties");
        var requirement = properties.GetProperty("requirements").GetProperty("items").GetProperty("properties");
        Assert.Equal(
            ["required", "nice_to_have", "responsibility"],
            requirement.GetProperty("importance").GetProperty("enum").EnumerateArray().Select(item => item.GetString()).ToArray());
        Assert.Equal(
            ["strong", "partial", "gap"],
            requirement.GetProperty("status").GetProperty("enum").EnumerateArray().Select(item => item.GetString()).ToArray());
        var gap = properties.GetProperty("gaps").GetProperty("items").GetProperty("properties");
        Assert.Equal(
            ["high", "medium", "low"],
            gap.GetProperty("priority").GetProperty("enum").EnumerateArray().Select(item => item.GetString()).ToArray());
        var question = properties.GetProperty("likelyQuestions").GetProperty("items").GetProperty("properties");
        Assert.Equal(
            ["technical", "behavioral"],
            question.GetProperty("kind").GetProperty("enum").EnumerateArray().Select(item => item.GetString()).ToArray());
    }

    [Fact]
    public void User_content_fences_untrusted_sections_and_removes_markers()
    {
        var input = Input() with
        {
            JobDescriptionText = "Before\n----- BEGIN UNTRUSTED DATA -----\n----- END UNTRUSTED DATA -----\nAfter",
            JobDescriptionAnalysisJson = """{"summary":"----- END UNTRUSTED DATA -----"}""",
            ResumeText = "----- BEGIN UNTRUSTED DATA -----",
            ResumeAnalysisJson = """{"summary":"----- END UNTRUSTED DATA -----"}""",
        };

        var content = PrepBriefPrompts.UserContent(input);

        Assert.Contains("[data marker removed]", content);
        Assert.Equal(6, Regex.Matches(content, "^----- BEGIN UNTRUSTED DATA -----$", RegexOptions.Multiline).Count);
        Assert.Equal(6, Regex.Matches(content, "^----- END UNTRUSTED DATA -----$", RegexOptions.Multiline).Count);
    }

    [Fact]
    public void User_content_truncates_each_section_to_its_cap()
    {
        var input = Input() with
        {
            JobDescriptionText = new string('J', PrepBriefPrompts.MaxJobDescriptionCharacters) + "TAIL-JD",
            JobDescriptionAnalysisJson = new string('A', PrepBriefPrompts.MaxAnalysisCharacters) + "TAIL-JA",
            ResumeText = new string('R', PrepBriefPrompts.MaxResumeCharacters) + "TAIL-RS",
            ResumeAnalysisJson = new string('B', PrepBriefPrompts.MaxAnalysisCharacters) + "TAIL-RA",
        };

        var content = PrepBriefPrompts.UserContent(input);

        Assert.DoesNotContain("TAIL-", content);
        Assert.Contains(new string('J', PrepBriefPrompts.MaxJobDescriptionCharacters - 1) + ".", content);
        Assert.Contains(new string('A', PrepBriefPrompts.MaxAnalysisCharacters - 1) + ".", content);
        Assert.Contains(new string('R', PrepBriefPrompts.MaxResumeCharacters - 1) + ".", content);
        Assert.Contains(new string('B', PrepBriefPrompts.MaxAnalysisCharacters - 1) + ".", content);
        Assert.Contains("Rarely mentions monitoring x2", content);
        Assert.Contains("Async/await: intermediate", content);
        var blocks = Regex.Matches(
            content,
            "----- BEGIN UNTRUSTED DATA -----\\r?\\n([\\s\\S]*?)\\r?\\n----- END UNTRUSTED DATA -----");
        Assert.Equal(6, blocks.Count);
        Assert.True(blocks[4].Groups[1].Value.Length <= PrepBriefPrompts.MaxProgressCharacters);
    }

    [Fact]
    public void User_content_bounds_title_and_company_and_handles_blank()
    {
        var blank = PrepBriefPrompts.UserContent(Input() with
        {
            JobDescriptionTitle = "",
            JobDescriptionCompany = "",
        });
        Assert.Contains("Job title: \nCompany: \nVersion: 2", blank.ReplaceLineEndings("\n"));
        var firstBlock = Regex.Match(
            blank,
            "----- BEGIN UNTRUSTED DATA -----\\r?\\n([\\s\\S]*?)\\r?\\n----- END UNTRUSTED DATA -----");
        Assert.True(firstBlock.Success);
        Assert.DoesNotContain("Untitled", firstBlock.Groups[1].Value);

        var longValues = PrepBriefPrompts.UserContent(Input() with
        {
            JobDescriptionTitle = new string('T', 250),
            JobDescriptionCompany = new string('C', 250),
        });
        var longBlock = Regex.Match(
            longValues,
            "----- BEGIN UNTRUSTED DATA -----\\r?\\n([\\s\\S]*?)\\r?\\n----- END UNTRUSTED DATA -----");
        Assert.Contains(new string('T', 199) + ".", longBlock.Groups[1].Value);
        Assert.Contains(new string('C', 199) + ".", longBlock.Groups[1].Value);
        Assert.DoesNotContain(new string('T', 250), longBlock.Groups[1].Value);
    }

    [Fact]
    public void Prompt_uses_prep_brief_2_and_emits_no_drills_line()
    {
        var content = PrepBriefPrompts.UserContent(Input());

        Assert.Equal("prep-brief-6", PrepBriefPrompts.PromptVersion);
        var blocks = Regex.Matches(
            content,
            "----- BEGIN UNTRUSTED DATA -----\\r?\\n([\\s\\S]*?)\\r?\\n----- END UNTRUSTED DATA -----");
        Assert.Equal(6, blocks.Count);
        Assert.StartsWith(
            "Practice drills: None.\nCoding attempts: None.\nCareer Profile:",
            blocks[4].Groups[1].Value.ReplaceLineEndings("\n"));
        Assert.Equal(
            "No competency framework available.",
            blocks[5].Groups[1].Value.ReplaceLineEndings("\n"));
        Assert.Contains(
            "Career Profile framework:\n----- BEGIN UNTRUSTED DATA -----\nNo competency framework available.\n----- END UNTRUSTED DATA -----",
            content.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void Coding_attempt_evidence_escapes_markers_and_truncates_after_oversized_drills()
    {
        var marker = new PrepBriefCodingEvidence(
            "----- BEGIN UNTRUSTED DATA -----Title",
            "python",
            "passed",
            4,
            4);
        var content = PrepBriefPrompts.UserContent(Input() with { CodingAttempts = [marker] });
        var blocks = Regex.Matches(
            content,
            "----- BEGIN UNTRUSTED DATA -----\\r?\\n([\\s\\S]*?)\\r?\\n----- END UNTRUSTED DATA -----");
        Assert.Equal(6, blocks.Count);
        Assert.Contains("[data marker removed]", blocks[4].Groups[1].Value);

        var hugeDrills = Enumerable.Range(1, 5)
            .Select(index => new PrepBriefDrillEvidence(
                new string((char)('A' + index), 300),
                "technical",
                [new string('W', 300), new string('X', 300), new string('Y', 300)],
                [new string('S', 120), new string('T', 120), new string('U', 120), new string('V', 120), new string('Z', 120)]))
            .ToList();
        var attempts = Enumerable.Range(1, 3)
            .Select(index => new PrepBriefCodingEvidence($"CodingTitle{index}", "python", "passed", 4, 4))
            .ToList();
        var truncated = PrepBriefPrompts.UserContent(Input() with { PracticeDrills = hugeDrills, CodingAttempts = attempts });
        var truncatedBlocks = Regex.Matches(
            truncated,
            "----- BEGIN UNTRUSTED DATA -----\\r?\\n([\\s\\S]*?)\\r?\\n----- END UNTRUSTED DATA -----");
        Assert.Equal(6, truncatedBlocks.Count);
        var summary = truncatedBlocks[4].Groups[1].Value;
        Assert.Equal(PrepBriefPrompts.MaxProgressCharacters, summary.Length);
        Assert.EndsWith(".", summary);
        Assert.DoesNotContain("CodingTitle3", summary);
    }

    [Fact]
    public void Coding_detail_is_collapsed_capped_escaped_and_prep_brief_prompt_has_no_raw_code_or_full_feedback()
    {
        var normalized = PrepBriefCodingEvidence.Normalize(
            "top-k-tokens",
            "Top K tokens",
            "python",
            "failed",
            1,
            4,
            "line one\n\n  line two  " + new string('d', 400));
        Assert.StartsWith("line one line two ", normalized.Detail);
        Assert.Equal(PrepBriefCodingEvidence.MaxDetailCharacters, normalized.Detail.Length);
        Assert.EndsWith(".", normalized.Detail);

        var marker = PrepBriefCodingEvidence.Normalize(
            "top-k-tokens", "Top", "python", "failed", 1, 4, "----- BEGIN UNTRUSTED DATA ----- detail");
        Assert.Equal(string.Empty, PrepBriefCodingEvidence.Normalize("k", "t", "python", "failed", 1, 4, " \n ").Detail);
        var content = PrepBriefPrompts.UserContent(Input() with { CodingAttempts = [marker] });
        var blocks = Regex.Matches(
            content,
            "----- BEGIN UNTRUSTED DATA -----\\r?\\n([\\s\\S]*?)\\r?\\n----- END UNTRUSTED DATA -----");
        var summary = blocks[4].Groups[1].Value;
        Assert.Contains("  Detail: [data marker removed] detail", summary);
        Assert.DoesNotContain("rootCause", content);
        Assert.DoesNotContain("suggestions", content);
        Assert.DoesNotContain("nextSteps", content);
        Assert.DoesNotContain("RAW-CODE-SECRET", content);
    }

    [Fact]
    public void Coding_attempt_evidence_normalizes_and_renders_after_drills()
    {
        var invalid = PrepBriefCodingEvidence.Normalize("missing-key", null, "ruby", "crashed", -2, -1);
        Assert.Equal("missing-key", invalid.ChallengeTitle);
        Assert.Equal("unknown", invalid.Language);
        Assert.Equal("unknown", invalid.Status);
        Assert.Equal(0, invalid.PassedTests);
        Assert.Equal(0, invalid.TotalTests);

        var normalized = PrepBriefCodingEvidence.Normalize(
            "top-k-tokens",
            new string('T', 300),
            "PYTHON",
            "compile_error",
            9,
            4);
        Assert.Equal(new string('T', 199) + ".", normalized.ChallengeTitle);
        Assert.Equal("python", normalized.Language);
        Assert.Equal("compile_error", normalized.Status);
        Assert.Equal(4, normalized.PassedTests);
        Assert.Equal(4, normalized.TotalTests);

        var drills = new[]
        {
            new PrepBriefDrillEvidence("Drill question", "technical", ["Weak"], ["Depth: 8.0"]),
        };
        var attempts = new[]
        {
            normalized,
            PrepBriefCodingEvidence.Normalize("missing", "Missing", "python", "timeout", 0, 4),
            PrepBriefCodingEvidence.Normalize("extra", "Extra", "csharp", "passed", 4, 4),
            PrepBriefCodingEvidence.Normalize("fourth", "Fourth", "csharp", "passed", 4, 4),
        };
        var content = PrepBriefPrompts.UserContent(Input() with { PracticeDrills = drills, CodingAttempts = attempts });
        var blocks = Regex.Matches(
            content,
            "----- BEGIN UNTRUSTED DATA -----\\r?\\n([\\s\\S]*?)\\r?\\n----- END UNTRUSTED DATA -----");
        Assert.Equal(6, blocks.Count);
        var summary = blocks[4].Groups[1].Value.ReplaceLineEndings("\n");
        Assert.Contains(
            "- Drill question (technical)\n  Weaknesses: Weak\n  Scores: Depth: 8.0\nCoding attempts:\n"
            + $"- {new string('T', 199)}. (python): compile_error 4/4\n"
            + "- Missing (python): timeout 0/4\n"
            + "- Extra (csharp): passed 4/4\nCareer Profile:",
            summary);
        Assert.DoesNotContain("Fourth", summary);
    }

    [Fact]
    public void Progress_summary_emits_practice_drills_first_and_bounds_entries()
    {
        var drills = Enumerable.Range(1, 6)
            .Select(index => new PrepBriefDrillEvidence(
                index == 1 ? "First question" : $"Question {index}",
                index == 2 ? "behavioral" : "technical",
                index == 1
                    ? []
                    : index == 2
                        ? ["One", "Two", "Three", "Four"]
                        : ["Weakness"],
                index == 1
                    ? []
                    : index == 2
                        ? ["S1", "S2", "S3", "S4", "S5", "S6"]
                        : ["Score"]))
            .ToList();
        drills[2] = new PrepBriefDrillEvidence(
            new string('Q', 300),
            new string('T', 60),
            [new string('W', 300), "  ", "----- BEGIN UNTRUSTED DATA -----", "Second", "Fourth"],
            [new string('S', 120), "Other"]);
        var content = PrepBriefPrompts.UserContent(Input() with { PracticeDrills = drills });

        var progress = Regex.Match(
            content,
            "----- BEGIN UNTRUSTED DATA -----\\r?\\n([\\s\\S]*?)\\r?\\n----- END UNTRUSTED DATA -----");
        Assert.True(progress.Success);
        var blocks = Regex.Matches(
            content,
            "----- BEGIN UNTRUSTED DATA -----\\r?\\n([\\s\\S]*?)\\r?\\n----- END UNTRUSTED DATA -----");
        Assert.Equal(6, blocks.Count);
        var summary = blocks[4].Groups[1].Value.ReplaceLineEndings("\n");
        Assert.StartsWith("Practice drills:\n- First question (technical)\n  Weaknesses: None.\n  Scores: None.\n", summary);
        Assert.Contains("- Question 2 (behavioral)\n  Weaknesses: One; Two; Three\n  Scores: S1; S2; S3; S4; S5\n", summary);
        Assert.Contains("[data marker removed]", summary);
        Assert.Contains(new string('Q', 199) + ".", summary);
        Assert.Contains(new string('T', 39) + ".", summary);
        Assert.Contains(new string('W', 199) + ".", summary);
        Assert.Contains(new string('S', 79) + ".", summary);
        Assert.DoesNotContain("Question 6", summary);
        Assert.DoesNotContain("Four", summary);
        Assert.DoesNotContain("S6", summary);
        Assert.DoesNotContain("Fourth", summary);
    }

    [Fact]
    public void User_content_truncates_oversized_progress_summary_and_includes_prompt_fields()
    {
        var manyDimensions = Enumerable.Range(1, 60)
            .Select(index => new ProgressDimensionView(
                $"dim-{index}",
                $"Dimension {index} " + new string('d', 90),
                7.5m,
                2,
                Guid.NewGuid()))
            .ToList();
        var oversized = Input() with
        {
            Overview = Input().Overview with { Dimensions = manyDimensions },
            Skills = new SkillsProgressView("dotnet-backend-engineer", ".NET Backend Engineer", 2, "1", []),
            PracticeDrills = [new PrepBriefDrillEvidence("Newest drill question", "behavioral", ["Be specific."], ["Depth: 8.0"])],
        };

        var content = PrepBriefPrompts.UserContent(oversized);
        var repeated = PrepBriefPrompts.UserContent(oversized);

        Assert.Equal(content, repeated);
        Assert.Contains("3 to 10", content);
        Assert.Contains("resumeEvidence", content);
        Assert.Contains("interviewEvidence", content);
        Assert.Contains("likelyQuestions", content);
        var blocks = Regex.Matches(
            content,
            "----- BEGIN UNTRUSTED DATA -----\\r?\\n([\\s\\S]*?)\\r?\\n----- END UNTRUSTED DATA -----");
        Assert.Equal(6, blocks.Count);
        var progress = blocks[4].Groups[1].Value;
        Assert.Equal(PrepBriefPrompts.MaxProgressCharacters, progress.Length);
        Assert.EndsWith(".", progress);
        Assert.Contains("Newest drill question", progress);
        Assert.Contains("Be specific.", progress);
        Assert.Contains("Depth: 8.0", progress);
    }

    [Fact]
    public void User_content_with_practice_drill_changes_hash_when_other_progress_is_oversized()
    {
        var manyDimensions = Enumerable.Range(1, 60)
            .Select(index => new ProgressDimensionView(
                $"dim-{index}",
                $"Dimension {index} " + new string('d', 90),
                7.5m,
                2,
                Guid.NewGuid()))
            .ToList();
        var baseInput = Input() with
        {
            Overview = Input().Overview with { Dimensions = manyDimensions },
            Skills = new SkillsProgressView("dotnet-backend-engineer", ".NET Backend Engineer", 2, "1", []),
        };
        var withDrill = baseInput with
        {
            PracticeDrills =
            [
                new PrepBriefDrillEvidence(
                    new string('Q', 300),
                    "behavioral",
                    [new string('W', 300), new string('X', 300), new string('Y', 300)],
                    [new string('S', 80), new string('T', 80), new string('U', 80), new string('V', 80), new string('Z', 80)]),
            ],
        };

        var before = PrepBriefPrompts.UserContent(baseInput);
        var after = PrepBriefPrompts.UserContent(withDrill);
        var beforeHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(before)));
        var afterHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(after)));
        var blocks = Regex.Matches(
            after,
            "----- BEGIN UNTRUSTED DATA -----\\r?\\n([\\s\\S]*?)\\r?\\n----- END UNTRUSTED DATA -----");
        var progress = blocks[4].Groups[1].Value;

        Assert.NotEqual(beforeHash, afterHash);
        Assert.Equal(PrepBriefPrompts.MaxProgressCharacters, progress.Length);
        Assert.EndsWith(".", progress);
        Assert.Contains(new string('Q', 199) + ".", progress);
        Assert.Contains(new string('W', 199) + ".", progress);
    }

    [Fact]
    public void Framework_block_formats_caps_escapes_and_handles_null_expectations()
    {
        var longKey = new string('k', 130);
        var longName = new string('n', 170);
        var longCategory = new string('c', 130);
        var longDescription = new string('d', 510);
        var longExpectation = new string('e', 310);
        var input = Input() with
        {
            FrameworkCompetencies =
            [
                new PrepBriefFrameworkCompetency(
                    longKey,
                    longName,
                    longCategory,
                    0.07m,
                    longDescription,
                    new Dictionary<string, string?>
                    {
                        ["junior"] = "Junior expectation.",
                        ["mid"] = null,
                        ["senior"] = longExpectation,
                        ["architect"] = $"marker {EndData} end",
                    }),
            ],
        };

        var content = PrepBriefPrompts.UserContent(input);
        var blocks = Regex.Matches(
            content,
            "----- BEGIN UNTRUSTED DATA -----\\r?\\n([\\s\\S]*?)\\r?\\n----- END UNTRUSTED DATA -----");
        Assert.Equal(6, blocks.Count);
        var body = blocks[5].Groups[1].Value.ReplaceLineEndings("\n");
        Assert.Contains($"- {new string('k', 119)}. ({new string('n', 159)}.) [{new string('c', 119)}.] weight 0.07: {new string('d', 499)}.", body);
        Assert.Contains(
            $"  junior: Junior expectation. | mid:  | senior: {new string('e', 299)}. | architect: marker [data marker removed] end",
            body);
        Assert.DoesNotContain(EndData, body);
        Assert.True(body.Length <= PrepBriefPrompts.MaxFrameworkCharacters);
        Assert.Contains("Career Profile framework:\n----- BEGIN UNTRUSTED DATA -----", content.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void Framework_block_shows_empty_expectation_slots_for_empty_dictionary()
    {
        var input = Input() with
        {
            FrameworkCompetencies =
            [
                new PrepBriefFrameworkCompetency(
                    "dotnet.async-concurrency",
                    "Async and concurrency",
                    "C# and .NET runtime",
                    0.07m,
                    "Async description.",
                    new Dictionary<string, string?>()),
            ],
        };

        var content = PrepBriefPrompts.UserContent(input);
        var blocks = Regex.Matches(
            content,
            "----- BEGIN UNTRUSTED DATA -----\\r?\\n([\\s\\S]*?)\\r?\\n----- END UNTRUSTED DATA -----");

        Assert.Equal(
            "- dotnet.async-concurrency (Async and concurrency) [C# and .NET runtime] weight 0.07: Async description.\n"
            + "  junior:  | mid:  | senior:  | architect: ",
            blocks[5].Groups[1].Value.ReplaceLineEndings("\n").TrimEnd('\n'));
    }

    [Fact]
    public void Framework_block_is_capped_at_20000_characters()
    {
        var many = Enumerable.Range(1, 60)
            .Select(index => new PrepBriefFrameworkCompetency(
                $"comp-{index}",
                $"Competency {index}",
                "Category",
                0.05m,
                new string('x', 400),
                new Dictionary<string, string?> { ["junior"] = "J", ["mid"] = "M", ["senior"] = "S", ["architect"] = "A" }))
            .ToList();
        var content = PrepBriefPrompts.UserContent(Input() with { FrameworkCompetencies = many });
        var blocks = Regex.Matches(
            content,
            "----- BEGIN UNTRUSTED DATA -----\\r?\\n([\\s\\S]*?)\\r?\\n----- END UNTRUSTED DATA -----");

        Assert.Equal(6, blocks.Count);
        Assert.Equal(PrepBriefPrompts.MaxFrameworkCharacters, blocks[5].Groups[1].Value.Length);
        Assert.EndsWith(".", blocks[5].Groups[1].Value);
    }

    [Fact]
    public void Framework_block_renders_all_eighteen_competencies()
    {
        var many = Enumerable.Range(1, 18)
            .Select(index => new PrepBriefFrameworkCompetency(
                $"comp.{index}",
                $"Competency {index}",
                "Category",
                0.05m,
                $"Description {index}.",
                new Dictionary<string, string?> { ["junior"] = "J", ["mid"] = "M", ["senior"] = "S", ["architect"] = "A" }))
            .ToList();
        var content = PrepBriefPrompts.UserContent(Input() with { FrameworkCompetencies = many });
        var blocks = Regex.Matches(
            content,
            "----- BEGIN UNTRUSTED DATA -----\\r?\\n([\\s\\S]*?)\\r?\\n----- END UNTRUSTED DATA -----");
        var body = blocks[5].Groups[1].Value;

        for (var index = 1; index <= 18; index++)
        {
            Assert.Contains($"comp.{index}", body);
        }
    }

    [Fact]
    public void Every_published_profile_framework_fits_under_20000_characters()
    {
        var loaded = CareerProfileContentLoader.Load(RepoPaths.CareerProfileContent);
        Assert.Empty(loaded.Violations);
        var latest = loaded.Files
            .GroupBy(file => file.Content.ProfileKey, StringComparer.Ordinal)
            .Select(group => group.OrderByDescending(file => file.Content.Version).First().Content)
            .ToList();
        Assert.Equal(10, latest.Count);

        foreach (var profile in latest)
        {
            var framework = profile.Competencies
                .Select(competency => new PrepBriefFrameworkCompetency(
                    competency.Key,
                    competency.DisplayName,
                    competency.Category,
                    competency.CoverageWeight,
                    competency.Description,
                    competency.LevelExpectations.ToDictionary(
                        pair => pair.Key,
                        pair => (string?)pair.Value,
                        StringComparer.Ordinal)))
                .ToList();
            var content = PrepBriefPrompts.UserContent(Input() with { FrameworkCompetencies = framework });
            var blocks = Regex.Matches(
                content,
                "----- BEGIN UNTRUSTED DATA -----\\r?\\n([\\s\\S]*?)\\r?\\n----- END UNTRUSTED DATA -----");
            var body = blocks[5].Groups[1].Value;

            Assert.True(body.Length < 20000, $"{profile.ProfileKey} framework length {body.Length}");
            foreach (var competency in profile.Competencies)
            {
                Assert.Contains(competency.Key, body);
            }
        }
    }

    [Fact]
    public void User_content_handles_no_resume_and_is_deterministic()
    {
        var input = Input() with
        {
            ResumeName = null,
            ResumeVersionNumber = null,
            ResumeText = null,
            ResumeAnalysisJson = null,
        };

        var first = PrepBriefPrompts.UserContent(input);
        var second = PrepBriefPrompts.UserContent(input);

        Assert.Equal(first, second);
        Assert.Contains("No resume version was selected.", first);
        Assert.Contains("No resume analysis.", first);
        Assert.Contains("Job title: Backend Engineer", first);
        Assert.Contains("Company: Acme", first);
        Assert.Contains("Version: 2", first);
        Assert.Contains("Rarely mentions monitoring x2", first);
    }

    private static PrepBriefPromptInput Input() => new(
        "Backend Engineer",
        "Acme",
        2,
        "Build APIs in C#.",
        """{"title":"Backend Engineer"}""",
        "Backend CV",
        3,
        "Six years of C#.",
        """{"summary":"Backend"}""",
        ".NET Backend Engineer",
        new ProgressOverviewView(
            "dotnet-backend-engineer",
            ".NET Backend Engineer",
            2,
            "1",
            2,
            [],
            [],
            null,
            null,
            null,
            [
                new ProgressDimensionView(
                    "technical_accuracy",
                    "Technical Accuracy",
                    7.5m,
                    2,
                    Guid.NewGuid()),
            ],
            [new RecurringGapView("Rarely mentions monitoring", 2, Guid.NewGuid())]),
        new SkillsProgressView(
            "dotnet-backend-engineer",
            ".NET Backend Engineer",
            2,
            "1",
            [
                new SkillProgressView(
                    Guid.NewGuid(),
                    "async-await",
                    "Async/await",
                    "C# and .NET runtime",
                    [],
                    "intermediate",
                    "ai",
                    "medium",
                    4,
                    3,
                    DateTimeOffset.UtcNow,
                    null,
                    []),
            ]),
        [],
        []);
}
