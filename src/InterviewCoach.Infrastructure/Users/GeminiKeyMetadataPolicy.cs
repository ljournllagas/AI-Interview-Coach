using InterviewCoach.Application.Settings;
using InterviewCoach.Domain.Users;

namespace InterviewCoach.Infrastructure.Users;

public static class GeminiKeyMetadataPolicy
{
    public static GeminiKeyMetadata Build(User user, UserGeminiApiKey? key)
    {
        var ownerFlag = user.IsLegacyOwner ? user.AppManagedKeyEnabled : (bool?)null;
        if (key is { Status: KeyStatuses.Active } && key.Ciphertext is not null)
        {
            return new GeminiKeyMetadata(
                GeminiKeyStates.Active,
                GeminiKeySources.Personal,
                Mask(key.KeyLast4),
                key.Tier,
                key.VerifiedAt,
                key.TierObservedAt,
                key.InvalidatedAt,
                key.RevokedAt,
                ownerFlag);
        }

        if (user.IsLegacyOwner && user.AppManagedKeyEnabled)
        {
            return new GeminiKeyMetadata(
                GeminiKeyStates.Active,
                GeminiKeySources.AppManaged,
                null,
                user.AppManagedKeyTier,
                null,
                user.AppManagedKeyTierObservedAt,
                null,
                null,
                true);
        }

        if (key is not null && key.Status is KeyStatuses.Invalid or KeyStatuses.Revoked)
        {
            return new GeminiKeyMetadata(
                key.Status,
                GeminiKeySources.None,
                Mask(key.KeyLast4),
                key.Tier,
                key.VerifiedAt,
                key.TierObservedAt,
                key.InvalidatedAt,
                key.RevokedAt,
                ownerFlag);
        }

        return new GeminiKeyMetadata(
            GeminiKeyStates.Missing,
            GeminiKeySources.None,
            null,
            null,
            null,
            null,
            null,
            null,
            ownerFlag);
    }

    public static string? Mask(string? last4) =>
        string.IsNullOrEmpty(last4) ? null : new string('•', 8) + last4;
}
