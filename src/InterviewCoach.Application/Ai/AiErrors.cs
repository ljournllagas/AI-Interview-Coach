namespace InterviewCoach.Application.Ai;

// Fixed messages only: provider text never reaches a problem detail or a log (R33).
public abstract class AiException(string message) : Exception(message);

public sealed class AiConsentRequiredException() : AiException("AI consent is required.");

public sealed class AiProviderUnavailableException() : AiException("The AI provider is temporarily unavailable.");

public sealed class AiOutputInvalidException() : AiException("The AI provider returned output that does not match the requested schema.");

public sealed class AiProviderException() : AiException("The AI provider returned an error.");

public sealed class AiBudgetLimitReachedException(string detail) : AiException(detail);
