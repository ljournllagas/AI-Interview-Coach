using System.Security.Cryptography;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Auth;
using InterviewCoach.Domain.Users;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Users;

public sealed class GeminiCredentialProvider(
    AppDbContext db,
    ICurrentUser currentUser,
    IUserKeyCipher cipher,
    GeminiOptions options,
    TimeProvider clock) : IGeminiCredentialProvider
{
    public async Task<AiCredential> ResolveAsync(CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var user = await db.Users.FirstAsync(row => row.Id == userId, ct);
        var key = await db.UserGeminiApiKeys.FirstOrDefaultAsync(ct);
        if (key is { Status: KeyStatuses.Active, Ciphertext: not null }
            && key.Nonce is not null
            && key.Tag is not null
            && key.EncryptionKeyVersion is { } version)
        {
            string plaintext;
            try
            {
                var encrypted = new EncryptedKey(key.Ciphertext, key.Nonce, key.Tag, version);
                plaintext = cipher.Decrypt(userId, encrypted);
                if (cipher.NeedsUpgrade(encrypted))
                {
                    var upgraded = cipher.Encrypt(userId, plaintext);
                    key.Ciphertext = upgraded.Ciphertext;
                    key.Nonce = upgraded.Nonce;
                    key.Tag = upgraded.Tag;
                    key.EncryptionKeyVersion = upgraded.KeyVersion;
                    key.UpdatedAt = clock.GetUtcNow();
                    await db.SaveChangesAsync(ct);
                }
            }
            catch (Exception exception) when (exception is CryptographicException or InvalidOperationException)
            {
                await MarkInvalidAsync(
                    new AiCredential(userId, string.Empty, KeySources.Personal, key.Tier),
                    ct);
                throw new AiKeyInvalidException();
            }

            return new AiCredential(userId, plaintext, KeySources.Personal, key.Tier);
        }

        if (user.IsLegacyOwner
            && user.AppManagedKeyEnabled
            && !string.IsNullOrWhiteSpace(options.ApiKey))
        {
            return new AiCredential(userId, options.ApiKey, KeySources.AppManaged, user.AppManagedKeyTier);
        }

        if (key?.Status == KeyStatuses.Invalid)
        {
            throw new AiKeyInvalidException();
        }

        if (key?.Status == KeyStatuses.Revoked)
        {
            throw new AiKeyRevokedException();
        }

        throw new AiKeyMissingException();
    }

    public async Task MarkInvalidAsync(AiCredential credential, CancellationToken ct)
    {
        if (credential.Source != KeySources.Personal)
        {
            return;
        }

        var key = await db.UserGeminiApiKeys.FirstOrDefaultAsync(ct);
        if (key is null)
        {
            return;
        }

        var now = clock.GetUtcNow();
        key.Status = KeyStatuses.Invalid;
        key.Ciphertext = null;
        key.Nonce = null;
        key.Tag = null;
        key.EncryptionKeyVersion = null;
        key.InvalidatedAt = now;
        key.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
    }

    public async Task RecordTierAsync(AiCredential credential, string tier, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (credential.Source == KeySources.Personal)
        {
            var key = await db.UserGeminiApiKeys.FirstOrDefaultAsync(ct);
            if (key is not null)
            {
                key.Tier = tier;
                key.TierObservedAt = now;
                key.UpdatedAt = now;
                await db.SaveChangesAsync(ct);
            }

            return;
        }

        if (credential.Source == KeySources.AppManaged)
        {
            var user = await db.Users.FirstOrDefaultAsync(row => row.Id == credential.UserId, ct);
            if (user is not null)
            {
                user.AppManagedKeyTier = tier;
                user.AppManagedKeyTierObservedAt = now;
                user.UpdatedAt = now;
                await db.SaveChangesAsync(ct);
            }
        }
    }
}
