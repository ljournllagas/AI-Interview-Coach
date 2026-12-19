using InterviewCoach.Application.Settings;
using InterviewCoach.Domain.Users;
using InterviewCoach.Infrastructure.Users;

namespace InterviewCoach.UnitTests.Users;

public sealed class GeminiKeyMetadataPolicyTests
{
    private static User User(bool legacy = false, bool appManaged = false, string tier = KeyTiers.Unknown) => new()
    {
        Id = Guid.NewGuid(),
        IsLegacyOwner = legacy,
        AppManagedKeyEnabled = appManaged,
        AppManagedKeyTier = tier,
    };

    private static UserGeminiApiKey Key(string status, string? last4 = "1234", string tier = KeyTiers.Unknown) => new()
    {
        Id = Guid.NewGuid(),
        Status = status,
        KeyLast4 = last4,
        Tier = tier,
        Ciphertext = status == KeyStatuses.Active ? [1] : null,
    };

    [Fact]
    public void Active_personal_key_wins_for_owner_and_non_owner()
    {
        var metadata = GeminiKeyMetadataPolicy.Build(
            User(legacy: true, appManaged: true),
            Key(KeyStatuses.Active, "9876", KeyTiers.Free));

        Assert.Equal(GeminiKeyStates.Active, metadata.State);
        Assert.Equal(GeminiKeySources.Personal, metadata.Source);
        Assert.Equal("••••••••9876", metadata.MaskedKey);
        Assert.Equal(KeyTiers.Free, metadata.Tier);
        Assert.True(metadata.AppManagedKeyEnabled);

        var nonOwner = GeminiKeyMetadataPolicy.Build(User(), Key(KeyStatuses.Active));
        Assert.Equal(GeminiKeySources.Personal, nonOwner.Source);
        Assert.Null(nonOwner.AppManagedKeyEnabled);
    }

    [Fact]
    public void Legacy_owner_app_managed_key_is_used_when_no_active_personal_key()
    {
        var metadata = GeminiKeyMetadataPolicy.Build(
            User(legacy: true, appManaged: true, tier: KeyTiers.Paid),
            Key(KeyStatuses.Invalid, "1234"));

        Assert.Equal(GeminiKeyStates.Active, metadata.State);
        Assert.Equal(GeminiKeySources.AppManaged, metadata.Source);
        Assert.Null(metadata.MaskedKey);
        Assert.Equal(KeyTiers.Paid, metadata.Tier);
        Assert.True(metadata.AppManagedKeyEnabled);
    }

    [Fact]
    public void Non_owner_never_receives_app_managed_key_and_invalid_revoked_missing_are_distinct()
    {
        var nonOwner = GeminiKeyMetadataPolicy.Build(
            User(legacy: false, appManaged: true),
            Key(KeyStatuses.Revoked, "4321"));
        Assert.Equal(GeminiKeyStates.Revoked, nonOwner.State);
        Assert.Equal(GeminiKeySources.None, nonOwner.Source);
        Assert.Equal("••••••••4321", nonOwner.MaskedKey);
        Assert.Null(nonOwner.AppManagedKeyEnabled);

        var invalid = GeminiKeyMetadataPolicy.Build(User(), Key(KeyStatuses.Invalid));
        Assert.Equal(GeminiKeyStates.Invalid, invalid.State);

        var missing = GeminiKeyMetadataPolicy.Build(User(), null);
        Assert.Equal(GeminiKeyStates.Missing, missing.State);
        Assert.Equal(GeminiKeySources.None, missing.Source);
        Assert.Null(missing.MaskedKey);
        Assert.Null(missing.AppManagedKeyEnabled);
    }
}
