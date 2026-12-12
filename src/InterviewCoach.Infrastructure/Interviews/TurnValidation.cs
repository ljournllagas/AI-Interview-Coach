using InterviewCoach.Application.Interviews;

namespace InterviewCoach.Infrastructure.Interviews;

public enum TurnDisposition
{
    Accept,
    Correct,
    Fallback,
    Failed,
}

public sealed record TurnDecision(
    TurnDisposition Disposition,
    string Question,
    string CompetencyKey,
    bool IsFollowUp,
    string QuestionType);

// R7's bounded correction rules; the provider's schema only types the strings.
public static class TurnValidation
{
    public const int MaxQuestionLength = 2000;

    public static TurnDecision Decide(
        TurnModel model,
        InterviewPlan plan,
        string requestedCompetency,
        string? answeredCompetency,
        int followUpsUsed,
        bool opening,
        bool corrected)
    {
        var question = model.Question?.Trim() ?? string.Empty;
        var questionType = model.QuestionType ?? string.Empty;
        var followUpAllowed = !opening
            && answeredCompetency is not null
            && followUpsUsed < plan.FollowUpCapPerCompetency;
        var requestedFollowUp = !opening && model.IsFollowUp;
        var typeValid = plan.QuestionTypeMix.ContainsKey(questionType);

        if (question.Length is 0 or > MaxQuestionLength)
        {
            return new TurnDecision(
                corrected ? TurnDisposition.Failed : TurnDisposition.Correct,
                question,
                requestedCompetency,
                false,
                string.Empty);
        }

        if (!typeValid || (requestedFollowUp && !followUpAllowed))
        {
            return corrected
                ? Fallback(question, requestedCompetency, plan)
                : new TurnDecision(TurnDisposition.Correct, question, requestedCompetency, false, string.Empty);
        }

        if (requestedFollowUp)
        {
            return new TurnDecision(
                TurnDisposition.Accept, question, answeredCompetency!, true, questionType);
        }

        return new TurnDecision(
            TurnDisposition.Accept, question, requestedCompetency, false, questionType);
    }

    private static TurnDecision Fallback(string question, string requestedCompetency, InterviewPlan plan) =>
        new(
            TurnDisposition.Fallback,
            question,
            requestedCompetency,
            false,
            plan.QuestionTypeMix.Keys.OrderBy(key => key, StringComparer.Ordinal).First());
}
