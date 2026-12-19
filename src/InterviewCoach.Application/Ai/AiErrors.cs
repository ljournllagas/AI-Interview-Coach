namespace InterviewCoach.Application.Ai;

// Fixed messages only: provider text never reaches a problem detail or a log (R33).
public abstract class AiException(string message) : Exception(message);

public sealed class AiConsentRequiredException() : AiException("AI consent is required.");

public sealed class AiProviderUnavailableException() : AiException("The AI provider is temporarily unavailable.");

public sealed class AiOutputInvalidException() : AiException("The AI provider returned output that does not match the requested schema.");

public sealed class AiProviderException() : AiException("The AI provider returned an error.");

public sealed class AiBudgetLimitReachedException(string detail) : AiException(detail);

public sealed class AiKeyMissingException() : AiException("Add your Gemini API key in Settings to use AI features.");

public sealed class AiKeyInvalidException() : AiException("Your Gemini API key was rejected by Google. Replace it in Settings.");

public sealed class AiKeyRevokedException() : AiException("You revoked your Gemini API key. Add a new key in Settings to use AI features.");

public sealed class AiFreeTierQuotaException(int retryAfterSeconds)
    : AiException($"Free-tier quota reached. Wait {retryAfterSeconds}s and try again, or enable billing on your Google AI project to upgrade.")
{
    public int RetryAfterSeconds { get; } = retryAfterSeconds;
}

public sealed class AiRateLimitException(int retryAfterSeconds)
    : AiException($"Rate limit reached. Wait {retryAfterSeconds}s and try again.")
{
    public int RetryAfterSeconds { get; } = retryAfterSeconds;
}

public sealed class AiBillingRequiredException() : AiException("Enable billing on your Google AI project to continue.");

public sealed class AiQuotaExceededException(int retryAfterSeconds)
    : AiException("Gemini quota reached. Wait or raise your quota, then try again.")
{
    public int RetryAfterSeconds { get; } = retryAfterSeconds;
}
