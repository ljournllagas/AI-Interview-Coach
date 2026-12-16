using InterviewCoach.Application.PrepBriefs;
using InterviewCoach.Infrastructure.PrepBriefs;

namespace InterviewCoach.UnitTests.PrepBriefs;

public sealed class PrepBriefValidationTests
{
    [Fact]
    public void Normalize_trims_lowercases_bounds_and_defaults_evidence()
    {
        var requirements = Enumerable.Range(1, 16)
            .Select(index => new PrepRequirementModel(
                $"  Requirement {index}  ",
                index == 1 ? " Required " : "NICE_TO_HAVE",
                index == 1 ? " STRONG " : "Partial",
                index == 1 ? "  " : new string('r', 600),
                "",
                "  Action  "))
            .ToList();
        var gaps = new List<PrepGapModel>
        {
            new(" Same Gap ", " HIGH ", new string('w', 600), " Do this. "),
            new("same gap", "low", "duplicate", "do that"),
            new(" Gap 2 ", "MEDIUM", "why", "act"),
            new(" GAP 2 ", "low", "duplicate", "act"),
            new(" Gap 3 ", "LOW", "why", "act"),
            new(" Gap 4 ", "low", "why", "act"),
            new(" Gap 5 ", "low", "why", "act"),
            new(" Gap 6 ", "low", "why", "act"),
        };
        var questions = Enumerable.Range(1, 11)
            .Select(index => new PrepQuestionModel(
                $"  Question {index}?  ",
                index == 1 ? " TECHNICAL " : "Behavioral",
                index == 1 ? "  " : " Focus "))
            .ToList();
        var actions = new List<string> { " Action 1 ", "Action 1" };
        actions.AddRange(Enumerable.Range(2, 8).Select(index => $"  Action {index}  "));
        var model = new PrepBriefModel(
            "  " + new string('s', 1100) + "  ",
            requirements,
            gaps,
            questions,
            actions);

        var result = PrepBriefValidation.Normalize(model);

        Assert.NotNull(result);
        Assert.Equal(1000, result!.Summary.Length);
        Assert.EndsWith(".", result.Summary);
        Assert.Equal(15, result.Requirements.Count);
        Assert.Equal("required", result.Requirements[0].Importance);
        Assert.Equal("strong", result.Requirements[0].Status);
        Assert.Equal("No resume evidence.", result.Requirements[0].ResumeEvidence);
        Assert.Equal("No interview evidence yet.", result.Requirements[0].InterviewEvidence);
        Assert.Equal(500, result.Requirements[1].ResumeEvidence.Length);
        Assert.Equal("No interview evidence yet.", result.Requirements[1].InterviewEvidence);
        Assert.Equal("Action", result.Requirements[0].Action);
        Assert.Equal(5, result.Gaps.Count);
        Assert.Equal(["Same Gap", "Gap 2", "Gap 3", "Gap 4", "Gap 5"], result.Gaps.Select(gap => gap.Title));
        Assert.Equal("high", result.Gaps[0].Priority);
        Assert.Equal(500, result.Gaps[0].Why.Length);
        Assert.Equal(10, result.LikelyQuestions.Count);
        Assert.Equal("technical", result.LikelyQuestions[0].Kind);
        Assert.Equal("General", result.LikelyQuestions[0].Focus);
        Assert.Equal(
            ["Action 1", "Action 2", "Action 3", "Action 4", "Action 5", "Action 6", "Action 7", "Action 8"],
            result.StudyActions);
    }

    [Fact]
    public void Normalize_drops_invalid_entries_and_returns_null_when_required_sections_empty()
    {
        var baseModel = new PrepBriefModel(
            "Summary",
            [new PrepRequirementModel("Requirement", "required", "strong", "Evidence", "", "Action")],
            [],
            [new PrepQuestionModel("Question?", "technical", "Focus")],
            ["Action"]);

        var invalidEntriesDropped = PrepBriefValidation.Normalize(baseModel with
        {
            Requirements =
            [
                new PrepRequirementModel("Bad enum", "unknown", "strong", "", "", "Action"),
                new PrepRequirementModel("", "required", "strong", "", "", "Action"),
                new PrepRequirementModel("Valid", "required", "partial", "", "", "Action"),
            ],
            Gaps =
            [
                new PrepGapModel("Bad gap", "urgent", "why", "action"),
                new PrepGapModel("", "high", "why", "action"),
                new PrepGapModel("Valid gap", "low", "", "action"),
            ],
            LikelyQuestions =
            [
                new PrepQuestionModel("Bad question", "conversational", "focus"),
                new PrepQuestionModel("Valid question?", "behavioral", ""),
            ],
        });

        Assert.NotNull(invalidEntriesDropped);
        Assert.Equal("Valid", Assert.Single(invalidEntriesDropped!.Requirements).Requirement);
        Assert.Equal("Valid gap", Assert.Single(invalidEntriesDropped.Gaps).Title);
        Assert.Equal("Valid question?", Assert.Single(invalidEntriesDropped.LikelyQuestions).Question);
        Assert.Equal("General", invalidEntriesDropped.LikelyQuestions[0].Focus);

        Assert.Null(PrepBriefValidation.Normalize(baseModel with { Summary = " " }));
        Assert.Null(PrepBriefValidation.Normalize(baseModel with
        {
            Requirements = [new PrepRequirementModel("Bad", "required", "unknown", "", "", "Action")],
        }));
        Assert.Null(PrepBriefValidation.Normalize(baseModel with
        {
            LikelyQuestions = [new PrepQuestionModel("", "technical", "Focus")],
        }));
        Assert.Null(PrepBriefValidation.Normalize(baseModel with
        {
            StudyActions = [" ", "  "],
        }));
        var gapsEmptyAllowed = PrepBriefValidation.Normalize(baseModel with { Gaps = [] });
        Assert.NotNull(gapsEmptyAllowed);
        Assert.Empty(gapsEmptyAllowed!.Gaps);
    }

    [Fact]
    public void Normalize_does_not_split_surrogate_pairs()
    {
        var summary = new string('a', 998) + "😀" + "tail";

        var result = PrepBriefValidation.Normalize(new PrepBriefModel(
            summary,
            [new PrepRequirementModel("Requirement", "required", "strong", "Evidence", "", "Action")],
            [],
            [new PrepQuestionModel("Question?", "technical", "Focus")],
            ["Action"]));

        Assert.NotNull(result);
        Assert.Equal(new string('a', 998) + ".", result!.Summary);
        for (var index = 0; index < result.Summary.Length; index++)
        {
            if (char.IsHighSurrogate(result.Summary[index]))
            {
                Assert.True(index + 1 < result.Summary.Length && char.IsLowSurrogate(result.Summary[index + 1]));
            }
        }
    }
}
