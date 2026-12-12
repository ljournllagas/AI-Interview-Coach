using InterviewCoach.Api.Errors;
using InterviewCoach.Application.Documents;

namespace InterviewCoach.Api.Endpoints;

public static class DocumentResults
{
    public static IResult ToHttp<T>(DocumentOutcome<T> outcome, Func<T, IResult> ok) => outcome switch
    {
        DocumentOutcome<T>.Ok success => ok(success.Value),
        DocumentOutcome<T>.Failed failed => ProblemMapping.Problem(failed.Status, failed.Code, failed.Detail),
        DocumentOutcome<T>.Invalid invalid => TypedResults.ValidationProblem(invalid.Errors),
        DocumentOutcome<T>.AiFailed aiFailed => ProblemMapping.ToProblem(aiFailed.Error),
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Unknown document outcome."),
    };
}
