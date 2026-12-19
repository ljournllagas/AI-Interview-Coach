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
        AiKeyMissingException => Problem(
            StatusCodes.Status409Conflict,
            "GEMINI_KEY_MISSING",
            "Add your Gemini API key in Settings to use AI features."),
        AiKeyInvalidException => Problem(
            StatusCodes.Status409Conflict,
            "GEMINI_KEY_INVALID",
            "Your Gemini API key was rejected by Google. Replace it in Settings."),
        AiKeyRevokedException => Problem(
            StatusCodes.Status409Conflict,
            "GEMINI_KEY_REVOKED",
            "You revoked your Gemini API key. Add a new key in Settings to use AI features."),
        AiFreeTierQuotaException quota => Problem(
            StatusCodes.Status429TooManyRequests,
            "GEMINI_FREE_TIER_QUOTA",
            $"Free-tier quota reached. Wait {quota.RetryAfterSeconds}s and try again, or enable billing on your Google AI project to upgrade.",
            new Dictionary<string, object?>
            {
                ["retryAfterSeconds"] = quota.RetryAfterSeconds,
                ["tier"] = "free",
            }),
        AiRateLimitException rate => Problem(
            StatusCodes.Status429TooManyRequests,
            "GEMINI_RATE_LIMITED",
            $"Rate limit reached. Wait {rate.RetryAfterSeconds}s and try again.",
            new Dictionary<string, object?> { ["retryAfterSeconds"] = rate.RetryAfterSeconds }),
        AiBillingRequiredException => Problem(
            StatusCodes.Status402PaymentRequired,
            "GEMINI_BILLING_REQUIRED",
            "Enable billing on your Google AI project to continue."),
        AiQuotaExceededException quota => Problem(
            StatusCodes.Status429TooManyRequests,
            "GEMINI_QUOTA_EXCEEDED",
            "Gemini quota reached. Wait or raise your quota, then try again.",
            new Dictionary<string, object?> { ["retryAfterSeconds"] = quota.RetryAfterSeconds }),
        _ => throw new ArgumentOutOfRangeException(nameof(exception), exception, "Not an AI error."),
    };

    public static IResult Problem(int statusCode, string code, string detail) =>
        Problem(statusCode, code, detail, null);

    public static IResult Problem(
        int statusCode,
        string code,
        string detail,
        IReadOnlyDictionary<string, object?>? extensions)
    {
        var all = new Dictionary<string, object?> { ["code"] = code };
        if (extensions is not null)
        {
            foreach (var pair in extensions)
            {
                all[pair.Key] = pair.Value;
            }
        }

        return TypedResults.Problem(
            title: code,
            detail: detail,
            statusCode: statusCode,
            extensions: all);
    }
}
