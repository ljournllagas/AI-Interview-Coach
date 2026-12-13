namespace InterviewCoach.Application.Interviews;

public sealed record LiveTokenView(
    string Token,
    string Model,
    string WebsocketUrl,
    DateTimeOffset ExpiresAt,
    DateTimeOffset NewSessionExpiresAt);
