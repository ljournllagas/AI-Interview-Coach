using System.Text;
using System.Text.Json;
using InterviewCoach.Application.Auth;
using InterviewCoach.Application.Documents;
using InterviewCoach.Application.Settings;
using InterviewCoach.Domain.Users;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Users;

public sealed class GeminiKeyService(
    AppDbContext db,
    ICurrentUser currentUser,
    IUserKeyCipher cipher,
    IGeminiKeyVerifier verifier,
    TimeProvider clock)
{
    public async Task<GeminiKeyMetadata> GetAsync(CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var user = await db.Users.FirstAsync(row => row.Id == userId, ct);
        var key = await db.UserGeminiApiKeys.FirstOrDefaultAsync(ct);
        return GeminiKeyMetadataPolicy.Build(user, key);
    }

    public async Task<DocumentOutcome<GeminiKeyMetadata>> SaveAsync(JsonElement body, CancellationToken ct)
    {
        if (body.ValueKind != JsonValueKind.Object
            || !body.TryGetProperty("apiKey", out var apiKeyElement)
            || apiKeyElement.ValueKind != JsonValueKind.String)
        {
            return Invalid("apiKey", "Enter your Gemini API key.");
        }

        var raw = apiKeyElement.GetString() ?? string.Empty;
        if (raw.Any(char.IsControl))
        {
            return Invalid("apiKey", "Remove control characters from the API key.");
        }

        var apiKey = raw.Trim();
        if (apiKey.Length == 0)
        {
            return Invalid("apiKey", "Enter your Gemini API key.");
        }

        if (apiKey.Length > 500)
        {
            return Invalid("apiKey", "API key must be 500 characters or fewer.");
        }

        var verification = await verifier.VerifyAsync(apiKey, ct);
        switch (verification.Kind)
        {
            case GeminiKeyVerificationKind.InvalidKey:
                return Failed(422, "GEMINI_KEY_INVALID", "Gemini rejected this API key. Check it in Google AI Studio and try again.");
            case GeminiKeyVerificationKind.BillingRequired:
                return Failed(402, "GEMINI_BILLING_REQUIRED", "Enable billing on your Google AI project to continue.");
            case GeminiKeyVerificationKind.Failed:
                return Failed(502, "GEMINI_KEY_VERIFICATION_FAILED", "Could not verify the key with Gemini. Try again later.");
            case GeminiKeyVerificationKind.Unavailable:
                return Failed(503, "GEMINI_KEY_VERIFICATION_UNAVAILABLE", "Could not reach Gemini to verify the key. Try again.");
        }

        var userId = currentUser.RequireUserId();
        var user = await db.Users.FirstAsync(row => row.Id == userId, ct);
        var key = await db.UserGeminiApiKeys.FirstOrDefaultAsync(ct);
        var now = clock.GetUtcNow();
        var encrypted = cipher.Encrypt(userId, apiKey);
        if (key is null)
        {
            key = new UserGeminiApiKey { Id = Guid.NewGuid(), UserId = userId, CreatedAt = now };
            db.UserGeminiApiKeys.Add(key);
        }

        key.Status = KeyStatuses.Active;
        key.Ciphertext = encrypted.Ciphertext;
        key.Nonce = encrypted.Nonce;
        key.Tag = encrypted.Tag;
        key.EncryptionKeyVersion = encrypted.KeyVersion;
        key.KeyLast4 = apiKey[^Math.Min(4, apiKey.Length)..];
        key.Tier = verification.Tier ?? KeyTiers.Unknown;
        key.TierObservedAt = verification.Tier is not null ? now : null;
        key.VerifiedAt = now;
        key.InvalidatedAt = null;
        key.RevokedAt = null;
        key.UpdatedAt = now;
        user.LimitedModeAcknowledgedAt = null;
        if (user.IsLegacyOwner)
        {
            user.AppManagedKeyEnabled = false;
        }

        user.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        return new DocumentOutcome<GeminiKeyMetadata>.Ok(GeminiKeyMetadataPolicy.Build(user, key));
    }

    public async Task<DocumentOutcome<GeminiKeyMetadata>> RevokeAsync(CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var user = await db.Users.FirstAsync(row => row.Id == userId, ct);
        var key = await db.UserGeminiApiKeys.FirstOrDefaultAsync(ct);
        var now = clock.GetUtcNow();
        if (key is not null)
        {
            key.Status = KeyStatuses.Revoked;
            key.RevokedAt = now;
            key.Ciphertext = null;
            key.Nonce = null;
            key.Tag = null;
            key.EncryptionKeyVersion = null;
            key.UpdatedAt = now;
        }

        if (user.IsLegacyOwner)
        {
            user.AppManagedKeyEnabled = false;
        }

        user.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        return new DocumentOutcome<GeminiKeyMetadata>.Ok(GeminiKeyMetadataPolicy.Build(user, key));
    }

    public async Task<DocumentOutcome<GeminiKeyMetadata>> SetAppManagedAsync(JsonElement body, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var user = await db.Users.FirstAsync(row => row.Id == userId, ct);
        if (!user.IsLegacyOwner)
        {
            return Failed(403, "OWNER_ONLY", "Only the account owner can change the app-managed Gemini key.");
        }

        if (body.ValueKind != JsonValueKind.Object
            || !body.TryGetProperty("enabled", out var enabledElement)
            || enabledElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            return Invalid("enabled", "Send true or false.");
        }

        user.AppManagedKeyEnabled = enabledElement.GetBoolean();
        user.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        var key = await db.UserGeminiApiKeys.FirstOrDefaultAsync(ct);
        return new DocumentOutcome<GeminiKeyMetadata>.Ok(GeminiKeyMetadataPolicy.Build(user, key));
    }

    private static DocumentOutcome<GeminiKeyMetadata> Invalid(string field, string message) =>
        new DocumentOutcome<GeminiKeyMetadata>.Invalid(
            new Dictionary<string, string[]> { [field] = [message] });

    private static DocumentOutcome<GeminiKeyMetadata> Failed(int status, string code, string detail) =>
        new DocumentOutcome<GeminiKeyMetadata>.Failed(status, code, detail);
}
