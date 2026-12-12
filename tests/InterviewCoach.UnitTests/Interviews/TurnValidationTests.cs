using InterviewCoach.Application.Interviews;
using InterviewCoach.Infrastructure.Interviews;

namespace InterviewCoach.UnitTests.Interviews;

public sealed class TurnValidationTests
{
    private const string Requested = "c0";
    private const string Answered = "c1";

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void An_empty_question_is_rejected(string? question)
    {
        var first = Decide(Turn(question: question!), corrected: false);

        Assert.Equal(TurnDisposition.Correct, first.Disposition);

        var second = Decide(Turn(question: question!), corrected: true);

        Assert.Equal(TurnDisposition.Failed, second.Disposition);
    }

    [Fact]
    public void A_question_over_two_thousand_characters_is_rejected()
    {
        var oversized = new string('q', 2001);

        Assert.Equal(TurnDisposition.Correct, Decide(Turn(question: oversized), corrected: false).Disposition);
        Assert.Equal(TurnDisposition.Failed, Decide(Turn(question: oversized), corrected: true).Disposition);
    }

    [Fact]
    public void An_unknown_question_type_requests_one_correction()
    {
        Assert.Equal(
            TurnDisposition.Correct,
            Decide(Turn(type: "not-a-type"), corrected: false).Disposition);
    }

    [Fact]
    public void A_follow_up_keeps_the_answered_competency()
    {
        var decision = Decide(Turn(isFollowUp: true), corrected: false);

        Assert.Equal(TurnDisposition.Accept, decision.Disposition);
        Assert.Equal(Answered, decision.CompetencyKey);
        Assert.True(decision.IsFollowUp);
    }

    [Fact]
    public void A_follow_up_beyond_the_cap_falls_back_to_the_requested_competency()
    {
        var decision = Decide(Turn(isFollowUp: true), corrected: true, followUpsUsed: 2);

        Assert.Equal(TurnDisposition.Fallback, decision.Disposition);
        Assert.Equal(Requested, decision.CompetencyKey);
        Assert.False(decision.IsFollowUp);
        Assert.Equal("concept", decision.QuestionType);
    }

    [Fact]
    public void A_still_invalid_type_falls_back_to_the_alphabetically_first_mix_key()
    {
        var plan = Plan(new Dictionary<string, decimal>(StringComparer.Ordinal)
        {
            ["zeta"] = 0.5m,
            ["alpha"] = 0.5m,
        });

        var decision = TurnValidation.Decide(
            Turn(type: "not-a-type"), plan, Requested, Answered, 0, opening: false, corrected: true);

        Assert.Equal(TurnDisposition.Fallback, decision.Disposition);
        Assert.Equal("alpha", decision.QuestionType);
    }

    [Fact]
    public void An_opening_follow_up_flag_is_ignored_and_persisted_as_primary()
    {
        var decision = TurnValidation.Decide(
            Turn(isFollowUp: true), Plan(), Requested, answeredCompetency: null, 0, opening: true, corrected: false);

        Assert.Equal(TurnDisposition.Accept, decision.Disposition);
        Assert.Equal(Requested, decision.CompetencyKey);
        Assert.False(decision.IsFollowUp);
    }

    private static TurnDecision Decide(TurnModel model, bool corrected, int followUpsUsed = 0) =>
        TurnValidation.Decide(model, Plan(), Requested, Answered, followUpsUsed, opening: false, corrected);

    private static TurnModel Turn(
        string question = "Tell me about the type system.",
        bool isFollowUp = false,
        string type = "concept") =>
        new(question, isFollowUp, type);

    private static InterviewPlan Plan(IReadOnlyDictionary<string, decimal>? mix = null) => new(
        "dotnet-backend-engineer",
        1,
        "r1",
        "mid",
        "mid",
        27,
        3,
        2,
        InterviewPlanner.PromptVersion,
        "test-reasoning",
        mix ?? new Dictionary<string, decimal>(StringComparer.Ordinal) { ["concept"] = 1m },
        new PlanDifficulty("junior", "senior"),
        new AdaptationRules(3, 2),
        [
            new PlanCompetency("c0", "C Zero", 0.6m, 13, 4, "mid", "objective", ["seed"]),
            new PlanCompetency("c1", "C One", 0.4m, 8, 3, "mid", "other", ["other seed"]),
        ]);
}
