using InterviewCoach.Application.Explainer;
using InterviewCoach.Infrastructure.Explainer;

namespace InterviewCoach.UnitTests.Explainer;

public sealed class ExplainerValidationTests
{
    private static readonly ExplainerCitation LessonCitation = new("lesson", "lesson:1", "Lesson 1: A");
    private static readonly ExplainerCitation ReferenceCitation = new("reference", "reference:1", "Reference: B");
    private static readonly ExplainerCitation PrepOne = new("prep_bank", "prep:1", "Prep C");
    private static readonly ExplainerCitation PrepTwo = new("prep_bank", "prep:2", "Prep D");
    private static readonly ExplainerCitation PrepThree = new("prep_bank", "prep:3", "Prep E");
    private static readonly ExplainerCitation PrepFour = new("prep_bank", "prep:4", "Prep F");
    private static readonly ExplainerCitation PrepFive = new("prep_bank", "prep:5", "Prep G");

    private static ExplainerCitation[] Allowed =>
        [LessonCitation, ReferenceCitation, PrepOne, PrepTwo, PrepThree, PrepFour, PrepFive];

    [Fact]
    public void Normalize_rejects_null_model_and_blank_explanation()
    {
        Assert.Null(ExplainerValidation.Normalize(null, Allowed));
        Assert.Null(ExplainerValidation.Normalize(new ExplainerModel(null, [new ExplainerCitationModel("lesson:1")]), Allowed));
        Assert.Null(ExplainerValidation.Normalize(new ExplainerModel("   ", [new ExplainerCitationModel("lesson:1")]), Allowed));
        Assert.Null(ExplainerValidation.Normalize(new ExplainerModel("", [new ExplainerCitationModel("lesson:1")]), Allowed));
    }

    [Fact]
    public void Normalize_enforces_the_explanation_length_bound()
    {
        var exact = new string('x', 2000);
        var exactResult = ExplainerValidation.Normalize(
            new ExplainerModel(exact, [new ExplainerCitationModel("lesson:1")]),
            Allowed);
        Assert.NotNull(exactResult);
        Assert.Equal(2000, exactResult!.Explanation.Length);

        Assert.Null(ExplainerValidation.Normalize(
            new ExplainerModel(new string('x', 2001), [new ExplainerCitationModel("lesson:1")]),
            Allowed));
    }

    [Theory]
    [InlineData("  First\r\n\r\n\r\nSecond\rThird  ", "First\n\nSecond\nThird")]
    [InlineData("A\n\n\n\nB", "A\n\nB")]
    [InlineData("A\n\nB", "A\n\nB")]
    [InlineData("A\rB", "A\nB")]
    public void Normalize_trims_normalizes_line_endings_and_collapses_newlines(string raw, string expected)
    {
        var result = ExplainerValidation.Normalize(
            new ExplainerModel(raw, [new ExplainerCitationModel("lesson:1")]),
            Allowed);
        Assert.NotNull(result);
        Assert.Equal(expected, result!.Explanation);
    }

    [Fact]
    public void Normalize_rejects_missing_empty_or_unknown_citations()
    {
        Assert.Null(ExplainerValidation.Normalize(new ExplainerModel("Text", null), Allowed));
        Assert.Null(ExplainerValidation.Normalize(new ExplainerModel("Text", []), Allowed));
        Assert.Null(ExplainerValidation.Normalize(new ExplainerModel("Text", [new ExplainerCitationModel("unknown")]), Allowed));
        Assert.Null(ExplainerValidation.Normalize(new ExplainerModel("Text", [new ExplainerCitationModel(null)]), Allowed));
        Assert.Null(ExplainerValidation.Normalize(new ExplainerModel("Text", [new ExplainerCitationModel("  ")]), Allowed));
    }

    [Fact]
    public void Normalize_filters_trims_and_returns_allowed_citations()
    {
        var trimmed = ExplainerValidation.Normalize(
            new ExplainerModel("Text", [new ExplainerCitationModel(" lesson:1 ")]),
            Allowed);
        Assert.NotNull(trimmed);
        Assert.Equal([LessonCitation], trimmed!.Citations);

        Assert.Null(ExplainerValidation.Normalize(
            new ExplainerModel("Text", [new ExplainerCitationModel("LESSON:1")]),
            Allowed));

        var mixed = ExplainerValidation.Normalize(
            new ExplainerModel("Text", [new ExplainerCitationModel("unknown"), new ExplainerCitationModel("reference:1")]),
            Allowed);
        Assert.NotNull(mixed);
        Assert.Equal([ReferenceCitation], mixed!.Citations);
    }

    [Fact]
    public void Normalize_dedupes_and_caps_citations()
    {
        var duplicates = ExplainerValidation.Normalize(
            new ExplainerModel("Text", [new ExplainerCitationModel("lesson:1"), new ExplainerCitationModel("lesson:1")]),
            Allowed);
        Assert.NotNull(duplicates);
        Assert.Single(duplicates!.Citations);

        var capped = ExplainerValidation.Normalize(
            new ExplainerModel(
                "Text",
                [
                    new ExplainerCitationModel("lesson:1"),
                    new ExplainerCitationModel("reference:1"),
                    new ExplainerCitationModel("prep:1"),
                    new ExplainerCitationModel("prep:2"),
                    new ExplainerCitationModel("prep:3"),
                ]),
            Allowed);
        Assert.NotNull(capped);
        Assert.Equal([LessonCitation, ReferenceCitation, PrepOne, PrepTwo], capped!.Citations);
    }

    [Fact]
    public void Normalize_uses_first_allowed_entry_and_returns_allowed_objects()
    {
        var firstAllowed = new ExplainerCitation("prep_bank", "dup:1", "First label");
        var secondAllowed = new ExplainerCitation("prep_bank", "dup:1", "Second label");
        var result = ExplainerValidation.Normalize(
            new ExplainerModel("Text", [new ExplainerCitationModel("dup:1")]),
            [firstAllowed, secondAllowed]);
        Assert.NotNull(result);
        Assert.Single(result!.Citations);
        Assert.Same(firstAllowed, result.Citations[0]);
        Assert.Equal(firstAllowed, result.Citations[0]);

        var multiple = ExplainerValidation.Normalize(
            new ExplainerModel("Text", [new ExplainerCitationModel("prep:2"), new ExplainerCitationModel("lesson:1")]),
            Allowed);
        Assert.NotNull(multiple);
        Assert.Equal([PrepTwo, LessonCitation], multiple!.Citations);
        Assert.All(multiple.Citations, citation => Assert.Contains(citation, Allowed));
    }
}
