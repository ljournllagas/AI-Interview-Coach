using InterviewCoach.Application.Ai;

namespace InterviewCoach.Api.Errors;

// Detail is a fixed sentence per code: provider text never reaches a response (R33).
public static class ProblemMapping
{
    public static IResult ToProblem(Exception exception) => exception switch
    {
        AiConsentRequiredException => Problem(
            StatusCodes.Status403Forbidden,
            "CONSENT_REQUIRED",
            "AI consent is required."),
        AiProviderUnavailableException => Problem(
            StatusCodes.Status503ServiceUnavailable,
            "AI_PROVIDER_TEMPORARILY_UNAVAILABLE",
            "The AI provider is temporarily unavailable. Try again."),
        AiOutputInvalidException => Problem(
            StatusCodes.Status502BadGateway,
            "AI_OUTPUT_INVALID",
            "The AI provider returned output that could not be used."),
        AiProviderException => Problem(
            StatusCodes.Status502BadGateway,
            "AI_PROVIDER_ERROR",
            "The AI provider returned an error."),
        AiBudgetLimitReachedException limit => Problem(
            StatusCodes.Status409Conflict,
            "AI_BUDGET_LIMIT_REACHED",
            limit.Message),
        _ => throw new ArgumentOutOfRangeException(nameof(exception), exception, "Not an AI error."),
    };

    public static IResult Problem(int statusCode, string code, string detail) =>
        TypedResults.Problem(
            title: code,
            detail: detail,
            statusCode: statusCode,
            extensions: new Dictionary<string, object?> { ["code"] = code });
}
