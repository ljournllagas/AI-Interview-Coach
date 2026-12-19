namespace InterviewCoach.Application.Ai;

public sealed record AiCredential(Guid UserId, string ApiKey, string Source, string Tier);
