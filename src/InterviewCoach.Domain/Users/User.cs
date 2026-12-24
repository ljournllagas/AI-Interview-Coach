namespace InterviewCoach.Domain.Users;

public sealed class User
{
    public Guid Id { get; set; }

    public string? Email { get; set; }

    public string? GoogleSubject { get; set; }

    public string? GoogleName { get; set; }

    public bool IsLegacyOwner { get; set; }

    public bool AppManagedKeyEnabled { get; set; }

    public string AppManagedKeyTier { get; set; } = KeyTiers.Unknown;

    public DateTimeOffset? AppManagedKeyTierObservedAt { get; set; }

    public DateTimeOffset? LimitedModeAcknowledgedAt { get; set; }

    public DateTimeOffset? OnboardingCompletedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public DateTimeOffset? LastSignedInAt { get; set; }
}
