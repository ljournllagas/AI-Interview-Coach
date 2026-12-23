using InterviewCoach.Application.Explainer;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Application.Study;

namespace InterviewCoach.UnitTests.Explainer;

public sealed class ExplainerRulesTests
{
    [Fact]
    public void Source_constants_and_modes_are_exact()
    {
        Assert.Equal("lesson", ExplainerSources.Lesson);
        Assert.Equal("reference", ExplainerSources.Reference);
        Assert.Equal("prep_bank", ExplainerSources.PrepBank);
        Assert.Equal("report", ExplainerSources.Report);
        Assert.Equal(["lesson", "reference", "prep_bank", "report"], ExplainerSources.All);

        Assert.Equal("report_dimension", ReportExplainerItemKinds.ReportDimension);
        Assert.Equal("priority_improvement", ReportExplainerItemKinds.PriorityImprovement);
        Assert.Equal("turn_improvement", ReportExplainerItemKinds.TurnImprovement);
        Assert.Equal("stronger_answer", ReportExplainerItemKinds.StrongerAnswer);
        Assert.Equal(
            ["report_dimension", "priority_improvement", "turn_improvement", "stronger_answer"],
            ReportExplainerItemKinds.All);

        Assert.Equal("simpler", ExplainerModes.Simpler);
        Assert.Equal("example", ExplainerModes.Example);
        Assert.Equal("why", ExplainerModes.Why);
        Assert.Equal(["simpler", "example", "why"], ExplainerModes.All);
    }

    [Fact]
    public void Caps_and_errors_are_exact()
    {
        Assert.Equal(500, ExplainerRules.MaxTitleCharacters);
        Assert.Equal(500, ExplainerRules.MaxOneWinCharacters);
        Assert.Equal(4000, ExplainerRules.MaxBodyCharacters);
        Assert.Equal(3000, ExplainerRules.MaxSectionCharacters);
        Assert.Equal(2000, ExplainerRules.MaxQuestionCharacters);
        Assert.Equal(4000, ExplainerRules.MaxModelAnswerCharacters);
        Assert.Equal(1000, ExplainerRules.MaxRubricSignalCharacters);
        Assert.Equal(6000, ExplainerRules.MaxSourceCharacters);
        Assert.Equal(2000, ExplainerRules.MaxExplanationCharacters);
        Assert.Equal(240, ExplainerRules.MaxCitationLabelCharacters);
        Assert.Equal(120, ExplainerRules.MaxSectionLabelCharacters);
        Assert.Equal(4, ExplainerRules.MaxCitations);

        Assert.Equal(
            (404, "CAREER_PROFILE_NOT_FOUND", "Career Profile not found."),
            ExplainerErrors.CareerProfileNotFound);
        Assert.Equal(
            (404, "STUDY_LESSON_NOT_FOUND", "Study lesson not found."),
            StudyErrors.LessonNotFound);
        Assert.Equal(
            (404, "STUDY_REFERENCE_DOC_NOT_FOUND", "Study reference not found."),
            StudyErrors.ReferenceDocNotFound);
        Assert.Equal(
            (502, "AI_OUTPUT_INVALID", "The AI provider returned output that could not be used."),
            StudyErrors.AiOutputInvalid);
        Assert.Equal(
            (403, "CONSENT_REQUIRED", "AI consent is required."),
            InterviewErrors.ConsentRequired);
    }

    [Fact]
    public void CreateCitation_normalizes_labels_and_keeps_kind_and_source_id()
    {
        Assert.Equal(new ExplainerCitation("lesson", "lesson:1", ""), ExplainerRules.CreateCitation("lesson", "lesson:1", null));
        Assert.Equal(new ExplainerCitation("lesson", "lesson:1", ""), ExplainerRules.CreateCitation("lesson", "lesson:1", "   "));
        Assert.Equal("Queue guide", ExplainerRules.CreateCitation("reference", "reference:1", "  Queue guide  ").Label);
        Assert.Equal(
            "First Second Third Fourth",
            ExplainerRules.CreateCitation("lesson", "lesson:1", "  First\r\nSecond\rThird\nFourth  ").Label);
        Assert.Equal("a  b", ExplainerRules.CreateCitation("lesson", "lesson:1", "a\n\nb").Label);

        var exact = new string('x', 240);
        Assert.Equal(exact, ExplainerRules.CreateCitation("lesson", "lesson:1", exact).Label);

        var clipped = ExplainerRules.CreateCitation("lesson", "lesson:1", new string('x', 241)).Label;
        Assert.Equal(240, clipped.Length);
        Assert.Equal(new string('x', 239) + ".", clipped);

        var surrogate = ExplainerRules.CreateCitation(
            "lesson",
            "lesson:1",
            new string('a', 238) + "\U0001F600" + new string('b', 10)).Label;
        Assert.Equal(239, surrogate.Length);
        Assert.Equal(new string('a', 238) + ".", surrogate);
        Assert.False(char.IsHighSurrogate(surrogate[^2]));

        var withNewline = new string('x', 239) + "\n" + "y";
        var clippedNewline = ExplainerRules.CreateCitation("lesson", "lesson:1", withNewline).Label;
        Assert.Equal(240, clippedNewline.Length);
        Assert.Equal(new string('x', 239) + ".", clippedNewline);
    }

    [Theory]
    [InlineData("simpler", "simpler")]
    [InlineData("example", "example")]
    [InlineData("why", "why")]
    [InlineData("  simpler  ", "simpler")]
    [InlineData("\texample\n", "example")]
    [InlineData(" why ", "why")]
    public void TryNormalizeMode_accepts_trimmed_allowlisted_modes(string raw, string expected)
    {
        Assert.True(ExplainerRules.TryNormalizeMode(raw, out var mode));
        Assert.Equal(expected, mode);
    }

    [Theory]
    [InlineData("Simpler")]
    [InlineData("WHY")]
    [InlineData("Example")]
    [InlineData("unknown")]
    [InlineData("simplify")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TryNormalizeMode_rejects_missing_wrong_case_or_unknown(string? raw)
    {
        Assert.False(ExplainerRules.TryNormalizeMode(raw, out var mode));
        Assert.Equal(string.Empty, mode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \n\t ")]
    [InlineData("Just text\nmore text")]
    public void SplitLessonSections_returns_empty_without_headings(string? body)
    {
        Assert.Empty(ExplainerRules.SplitLessonSections(body));
    }

    [Fact]
    public void SplitLessonSections_keeps_intro_and_heading_blocks()
    {
        var sections = ExplainerRules.SplitLessonSections("Intro line\n\n## First\nBody A\n\n## Second\nBody B");

        Assert.Equal(3, sections.Count);
        Assert.Equal(new ExplainerSection(0, "Introduction", "Intro line"), sections[0]);
        Assert.Equal(new ExplainerSection(1, "First", "## First\nBody A"), sections[1]);
        Assert.Equal(new ExplainerSection(2, "Second", "## Second\nBody B"), sections[2]);
    }

    [Fact]
    public void SplitLessonSections_omits_blank_intro_and_keeps_heading_only_sections()
    {
        var blankIntro = ExplainerRules.SplitLessonSections("\n  \n## First\nBody");
        Assert.Single(blankIntro);
        Assert.Equal(new ExplainerSection(0, "First", "## First\nBody"), blankIntro[0]);

        var onlyHeading = ExplainerRules.SplitLessonSections("## Only");
        Assert.Single(onlyHeading);
        Assert.Equal(new ExplainerSection(0, "Only", "## Only"), onlyHeading[0]);

        var multiple = ExplainerRules.SplitLessonSections("## One\n## Two");
        Assert.Equal(2, multiple.Count);
        Assert.Equal(new ExplainerSection(0, "One", "## One"), multiple[0]);
        Assert.Equal(new ExplainerSection(1, "Two", "## Two"), multiple[1]);
    }

    [Fact]
    public void SplitLessonSections_normalizes_crlf_and_cr()
    {
        var lf = ExplainerRules.SplitLessonSections("Intro\n## First\nBody\n## Second\nBody 2");
        var crlf = ExplainerRules.SplitLessonSections("Intro\r\n## First\r\nBody\r\n## Second\r\nBody 2");
        var cr = ExplainerRules.SplitLessonSections("Intro\r## First\rBody\r## Second\rBody 2");

        Assert.Equal(lf, crlf);
        Assert.Equal(lf, cr);
        Assert.Equal(3, lf.Count);
        Assert.Equal([0, 1, 2], lf.Select(section => section.Index));
    }

    [Theory]
    [InlineData("## What is C#", "What is C#")]
    [InlineData("## C#", "C#")]
    [InlineData("## Title ##", "Title")]
    [InlineData("## Title ###   ", "Title")]
    [InlineData("##\tTabbed heading", "Tabbed heading")]
    [InlineData("## #", "#")]
    [InlineData("## Foo# ##", "Foo#")]
    public void SplitLessonSections_strips_heading_markers(string heading, string expected)
    {
        var sections = ExplainerRules.SplitLessonSections(heading);
        Assert.Single(sections);
        Assert.Equal(expected, sections[0].Label);
        Assert.Equal(heading, sections[0].Text);
    }

    [Fact]
    public void SplitLessonSections_accepts_one_to_six_hashes()
    {
        for (var count = 1; count <= 6; count++)
        {
            var heading = new string('#', count) + " H" + count;
            var sections = ExplainerRules.SplitLessonSections(heading);
            Assert.Single(sections);
            Assert.Equal("H" + count, sections[0].Label);
        }

        Assert.Empty(ExplainerRules.SplitLessonSections("####### nope"));
        Assert.Empty(ExplainerRules.SplitLessonSections("#NoSpace"));
        Assert.Empty(ExplainerRules.SplitLessonSections(" # Leading"));
    }

    [Fact]
    public void SplitLessonSections_keeps_duplicate_labels_and_internal_blank_lines()
    {
        var duplicate = ExplainerRules.SplitLessonSections("## Same\nA\n## Same\nB");
        Assert.Equal(2, duplicate.Count);
        Assert.Equal(0, duplicate[0].Index);
        Assert.Equal(1, duplicate[1].Index);
        Assert.Equal("Same", duplicate[0].Label);
        Assert.Equal("Same", duplicate[1].Label);

        var blanks = ExplainerRules.SplitLessonSections("\n## A\n\nline\n\n");
        Assert.Single(blanks);
        Assert.Equal("## A\n\nline", blanks[0].Text);
    }

    [Fact]
    public void SplitLessonSections_ignores_headings_inside_fences()
    {
        var sections = ExplainerRules.SplitLessonSections(
            "Intro\n```\n## Inside fence\n# still inside\n```\n## Real heading\nBody");
        Assert.Equal(2, sections.Count);
        Assert.Equal(
            new ExplainerSection(0, "Introduction", "Intro\n```\n## Inside fence\n# still inside\n```"),
            sections[0]);
        Assert.Equal(new ExplainerSection(1, "Real heading", "## Real heading\nBody"), sections[1]);

        Assert.Empty(ExplainerRules.SplitLessonSections("  ~~~\n# hidden\n  ~~~"));
        Assert.Empty(ExplainerRules.SplitLessonSections("```\n# comment\n```"));
        Assert.Empty(ExplainerRules.SplitLessonSections("Intro\n```\n# still open"));
        Assert.Equal(
            ["Real"],
            ExplainerRules.SplitLessonSections("Intro\n```\n# hidden\n```\n## Real\nBody")
                .Select(section => section.Label)
                .Skip(1));
    }

    [Fact]
    public void SplitLessonSections_clips_long_and_surrogate_labels()
    {
        var ascii = new string('a', 120);
        Assert.Equal(120, ExplainerRules.SplitLessonSections("## " + ascii)[0].Label.Length);
        Assert.Equal(ascii, ExplainerRules.SplitLessonSections("## " + ascii)[0].Label);

        var longLabel = ExplainerRules.SplitLessonSections("## " + new string('a', 121))[0];
        Assert.Equal(new string('a', 119) + "…", longLabel.Label);
        Assert.Equal(120, longLabel.Label.Length);

        var surrogateHeading = "## " + new string('a', 118) + "\U0001F600" + "tail";
        var surrogate = ExplainerRules.SplitLessonSections(surrogateHeading)[0];
        Assert.Equal(new string('a', 118) + "…", surrogate.Label);
        Assert.Equal(119, surrogate.Label.Length);
        Assert.Equal(surrogateHeading, surrogate.Text);
    }
}
