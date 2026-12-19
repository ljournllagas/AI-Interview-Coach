namespace InterviewCoach.Domain.Users;

public sealed class UserGeminiApiKey : IUserOwned
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public string Status { get; set; } = KeyStatuses.Active;

    public byte[]? Ciphertext { get; set; }

    public byte[]? Nonce { get; set; }

    public byte[]? Tag { get; set; }

    public int? EncryptionKeyVersion { get; set; }

    public string? KeyLast4 { get; set; }

    public string Tier { get; set; } = KeyTiers.Unknown;

    public DateTimeOffset? TierObservedAt { get; set; }

    public DateTimeOffset? VerifiedAt { get; set; }

    public DateTimeOffset? InvalidatedAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
