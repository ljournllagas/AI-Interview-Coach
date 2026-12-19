using InterviewCoach.Domain.Users;

namespace InterviewCoach.Application.Settings;

public sealed record GeminiKeyMetadata(
    string State,
    string Source,
    string? MaskedKey,
    string? Tier,
    DateTimeOffset? VerifiedAt,
    DateTimeOffset? TierObservedAt,
    DateTimeOffset? InvalidatedAt,
    DateTimeOffset? RevokedAt,
    bool? AppManagedKeyEnabled);

public static class GeminiKeyStates
{
    public const string Missing = "missing";

    public const string Active = "active";

    public const string Invalid = "invalid";

    public const string Revoked = "revoked";
}

public static class GeminiKeySources
{
    public const string Personal = KeySources.Personal;

    public const string AppManaged = KeySources.AppManaged;

    public const string None = KeySources.None;
}
