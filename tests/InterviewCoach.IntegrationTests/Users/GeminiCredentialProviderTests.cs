using System.Text;
using System.Text.Json;
using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Auth;
using InterviewCoach.Application.Settings;
using InterviewCoach.Domain.DeveloperProfiles;
using InterviewCoach.Domain.Settings;
using InterviewCoach.Domain.Users;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.Infrastructure.Security;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace InterviewCoach.IntegrationTests.Users;

[Collection("api")]
public sealed class GeminiCredentialProviderTests(ApiFactory factory)
{
    private const string CurrentConsent = "2026-12-22-grounded-explainer";
    private const string AppManagedKey = "test-gemini-key";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Active_personal_key_decrypts_and_lazy_upgrades_to_active_key_version()
    {
        var key1 = Convert.ToBase64String(Enumerable.Range(1, 32).Select(index => (byte)index).ToArray());
        var key2 = Convert.ToBase64String(Enumerable.Range(33, 32).Select(index => (byte)index).ToArray());
        var userId = Guid.NewGuid();
        const string plaintext = "AIza-old-version-key-1111";
        var oldCipher = new AesGcmUserKeyCipher(new UserKeyEncryptionOptions
        {
            ActiveVersion = 1,
            Keys = new Dictionary<string, string> { ["1"] = key1 },
        });
        var oldEncrypted = oldCipher.Encrypt(userId, plaintext);

        using var host = factory.WithConfig(
            ("UserKeyEncryption:ActiveVersion", "2"),
            ("UserKeyEncryption:Keys:1", key1),
            ("UserKeyEncryption:Keys:2", key2));

        using (ApiFactory.UserScope(userId))
        await using (var db = factory.CreateDbContextForUser(userId))
        {
            await SeedUserAsync(db, new User
            {
                Id = userId,
                Email = "lazy-upgrade@example.test",
                GoogleSubject = "sub-lazy-upgrade",
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            });
            db.UserGeminiApiKeys.Add(new UserGeminiApiKey
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Status = KeyStatuses.Active,
                Ciphertext = oldEncrypted.Ciphertext,
                Nonce = oldEncrypted.Nonce,
                Tag = oldEncrypted.Tag,
                EncryptionKeyVersion = oldEncrypted.KeyVersion,
                KeyLast4 = "1111",
                Tier = KeyTiers.Unknown,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync(Ct);
        }

        using var scope = host.Services.CreateScope();
        using (ApiFactory.UserScope(userId))
        {
            var provider = scope.ServiceProvider.GetRequiredService<IGeminiCredentialProvider>();
            var credential = await provider.ResolveAsync(Ct);
            Assert.Equal(plaintext, credential.ApiKey);
            Assert.Equal(KeySources.Personal, credential.Source);
            Assert.Equal(userId, credential.UserId);
        }

        using (ApiFactory.UserScope(userId))
        await using (var check = factory.CreateDbContextForUser(userId))
        {
            var row = await check.UserGeminiApiKeys.SingleAsync(Ct);
            Assert.Equal(2, row.EncryptionKeyVersion);
            Assert.NotEqual(oldEncrypted.Ciphertext, row.Ciphertext);
            Assert.NotEqual(Encoding.UTF8.GetBytes(plaintext), row.Ciphertext);
        }

        using var secondScope = host.Services.CreateScope();
        using (ApiFactory.UserScope(userId))
        {
            var provider = secondScope.ServiceProvider.GetRequiredService<IGeminiCredentialProvider>();
            Assert.Equal(plaintext, (await provider.ResolveAsync(Ct)).ApiKey);
        }
    }

    [Fact]
    public async Task Resolution_prefers_personal_key_then_owner_app_key_and_never_falls_back_for_non_owners()
    {
        using var host = factory.WithConfig(("Gemini:ApiKey", AppManagedKey));
        var ownerId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var options = UserKeyEncryptionOptions.FromConfiguration(host.Services.GetRequiredService<IConfiguration>());
        var cipher = new AesGcmUserKeyCipher(options);
        var personal = cipher.Encrypt(ownerId, "AIza-owner-personal-1234");

        using (ApiFactory.UserScope(ownerId))
        await using (var db = factory.CreateDbContextForUser(ownerId))
        {
            await SeedUserAsync(db, new User
            {
                Id = ownerId,
                Email = "owner-fallback@example.test",
                GoogleSubject = "sub-owner-fallback",
                IsLegacyOwner = true,
                AppManagedKeyEnabled = true,
                AppManagedKeyTier = KeyTiers.Paid,
                CreatedAt = now,
                UpdatedAt = now,
            });
            db.UserGeminiApiKeys.Add(new UserGeminiApiKey
            {
                Id = Guid.NewGuid(),
                UserId = ownerId,
                Status = KeyStatuses.Active,
                Ciphertext = personal.Ciphertext,
                Nonce = personal.Nonce,
                Tag = personal.Tag,
                EncryptionKeyVersion = personal.KeyVersion,
                KeyLast4 = "1234",
                Tier = KeyTiers.Unknown,
                CreatedAt = now,
                UpdatedAt = now,
            });
            await db.SaveChangesAsync(Ct);
        }

        using (ApiFactory.UserScope(otherId))
        await using (var db = factory.CreateDbContextForUser(otherId))
        {
            await SeedUserAsync(db, new User
            {
                Id = otherId,
                Email = "non-owner-fallback@example.test",
                GoogleSubject = "sub-non-owner-fallback",
                IsLegacyOwner = false,
                AppManagedKeyEnabled = true,
                CreatedAt = now,
                UpdatedAt = now,
            });
            await db.SaveChangesAsync(Ct);
        }

        using (var scope = host.Services.CreateScope())
        using (ApiFactory.UserScope(ownerId))
        {
            var provider = scope.ServiceProvider.GetRequiredService<IGeminiCredentialProvider>();
            var personalCredential = await provider.ResolveAsync(Ct);
            Assert.Equal("AIza-owner-personal-1234", personalCredential.ApiKey);
            Assert.Equal(KeySources.Personal, personalCredential.Source);
        }

        using (ApiFactory.UserScope(ownerId))
        await using (var db = factory.CreateDbContextForUser(ownerId))
        {
            var row = await db.UserGeminiApiKeys.SingleAsync(Ct);
            row.Status = KeyStatuses.Revoked;
            row.RevokedAt = now;
            row.Ciphertext = null;
            row.Nonce = null;
            row.Tag = null;
            row.EncryptionKeyVersion = null;
            await db.SaveChangesAsync(Ct);
        }

        using (var scope = host.Services.CreateScope())
        using (ApiFactory.UserScope(ownerId))
        {
            var provider = scope.ServiceProvider.GetRequiredService<IGeminiCredentialProvider>();
            var appCredential = await provider.ResolveAsync(Ct);
            Assert.Equal(AppManagedKey, appCredential.ApiKey);
            Assert.Equal(KeySources.AppManaged, appCredential.Source);
            Assert.Equal(KeyTiers.Paid, appCredential.Tier);
        }

        using (ApiFactory.UserScope(ownerId))
        await using (var db = factory.CreateDbContextForUser(ownerId))
        {
            var user = await db.Users.SingleAsync(row => row.Id == ownerId, Ct);
            user.AppManagedKeyEnabled = false;
            user.UpdatedAt = now;
            await db.SaveChangesAsync(Ct);
        }

        using (var scope = host.Services.CreateScope())
        using (ApiFactory.UserScope(ownerId))
        {
            var provider = scope.ServiceProvider.GetRequiredService<IGeminiCredentialProvider>();
            await Assert.ThrowsAsync<AiKeyRevokedException>(() => provider.ResolveAsync(Ct));
        }

        using (ApiFactory.UserScope(ownerId))
        await using (var db = factory.CreateDbContextForUser(ownerId))
        {
            db.UserGeminiApiKeys.RemoveRange(await db.UserGeminiApiKeys.ToListAsync(Ct));
            await db.SaveChangesAsync(Ct);
        }

        using (var scope = host.Services.CreateScope())
        using (ApiFactory.UserScope(ownerId))
        {
            var provider = scope.ServiceProvider.GetRequiredService<IGeminiCredentialProvider>();
            await Assert.ThrowsAsync<AiKeyMissingException>(() => provider.ResolveAsync(Ct));
        }

        using (var scope = host.Services.CreateScope())
        using (ApiFactory.UserScope(otherId))
        {
            var provider = scope.ServiceProvider.GetRequiredService<IGeminiCredentialProvider>();
            await Assert.ThrowsAsync<AiKeyMissingException>(() => provider.ResolveAsync(Ct));
        }

        using (ApiFactory.UserScope(otherId))
        await using (var db = factory.CreateDbContextForUser(otherId))
        {
            db.UserGeminiApiKeys.Add(new UserGeminiApiKey
            {
                Id = Guid.NewGuid(),
                UserId = otherId,
                Status = KeyStatuses.Invalid,
                KeyLast4 = "0000",
                Tier = KeyTiers.Unknown,
                InvalidatedAt = now,
                CreatedAt = now,
                UpdatedAt = now,
            });
            await db.SaveChangesAsync(Ct);
        }

        using (var scope = host.Services.CreateScope())
        using (ApiFactory.UserScope(otherId))
        {
            var provider = scope.ServiceProvider.GetRequiredService<IGeminiCredentialProvider>();
            await Assert.ThrowsAsync<AiKeyInvalidException>(() => provider.ResolveAsync(Ct));
        }
    }

    [Fact]
    public async Task Ciphertext_moved_between_users_marks_the_key_invalid_and_wipes_material()
    {
        using var host = factory.WithConfig(("Gemini:ApiKey", AppManagedKey));
        var ownerId = Guid.NewGuid();
        var thiefId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var cipher = new AesGcmUserKeyCipher(
            UserKeyEncryptionOptions.FromConfiguration(host.Services.GetRequiredService<IConfiguration>()));
        var encrypted = cipher.Encrypt(ownerId, "AIza-user-bound-key");

        using (ApiFactory.UserScope(thiefId))
        await using (var db = factory.CreateDbContextForUser(thiefId))
        {
            await SeedUserAsync(db, new User
            {
                Id = thiefId,
                Email = "cipher-move@example.test",
                GoogleSubject = "sub-cipher-move",
                CreatedAt = now,
                UpdatedAt = now,
            });
            db.UserGeminiApiKeys.Add(new UserGeminiApiKey
            {
                Id = Guid.NewGuid(),
                UserId = thiefId,
                Status = KeyStatuses.Active,
                Ciphertext = encrypted.Ciphertext,
                Nonce = encrypted.Nonce,
                Tag = encrypted.Tag,
                EncryptionKeyVersion = encrypted.KeyVersion,
                KeyLast4 = "9999",
                Tier = KeyTiers.Unknown,
                CreatedAt = now,
                UpdatedAt = now,
            });
            await db.SaveChangesAsync(Ct);
        }

        using var scope = host.Services.CreateScope();
        using (ApiFactory.UserScope(thiefId))
        {
            var provider = scope.ServiceProvider.GetRequiredService<IGeminiCredentialProvider>();
            await Assert.ThrowsAsync<AiKeyInvalidException>(() => provider.ResolveAsync(Ct));
        }

        using (ApiFactory.UserScope(thiefId))
        await using (var db = factory.CreateDbContextForUser(thiefId))
        {
            var row = await db.UserGeminiApiKeys.SingleAsync(Ct);
            Assert.Equal(KeyStatuses.Invalid, row.Status);
            Assert.Null(row.Ciphertext);
            Assert.Null(row.Nonce);
            Assert.Null(row.Tag);
            Assert.Null(row.EncryptionKeyVersion);
        }
    }

    [Fact]
    public async Task App_managed_quota_evidence_updates_the_owner_user_tier()
    {
        var handler = new FakeGeminiHttpHandler
        {
            Respond = (_, _) => FakeGeminiHttpHandler.Json(
                System.Net.HttpStatusCode.TooManyRequests,
                FakeGeminiHttpHandler.FreeTierQuotaBody(17)),
        };
        using var host = factory.WithGeminiTestBoundary(handler, null, ("Gemini:ApiKey", AppManagedKey));
        var ownerId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        using (ApiFactory.UserScope(ownerId))
        await using (var db = factory.CreateDbContextForUser(ownerId))
        {
            await SeedUserAsync(db, new User
            {
                Id = ownerId,
                Email = "owner-tier@example.test",
                GoogleSubject = "sub-owner-tier",
                IsLegacyOwner = true,
                AppManagedKeyEnabled = true,
                AppManagedKeyTier = KeyTiers.Unknown,
                OnboardingCompletedAt = now,
                CreatedAt = now,
                UpdatedAt = now,
            });
        }

        using (var scope = host.Services.CreateScope())
        using (ApiFactory.UserScope(ownerId))
        {
            var credentials = scope.ServiceProvider.GetRequiredService<IGeminiCredentialProvider>();
            var credential = await credentials.ResolveAsync(Ct);
            Assert.Equal(AppManagedKey, credential.ApiKey);
            Assert.Equal(KeySources.AppManaged, credential.Source);

            var provider = scope.ServiceProvider.GetRequiredService<IGenerativeAIProvider>();
            var request = new StructuredRequest(
                "owner-app-tier-probe",
                TaskAliases.TextEconomy,
                "system",
                "user",
                """{"type":"object","properties":{"ok":{"type":"boolean"}},"required":["ok"]}""",
                null);
            var error = await Assert.ThrowsAsync<AiFreeTierQuotaException>(
                () => provider.GenerateStructuredAsync<OwnerProbe>(request, Ct));
            Assert.Equal(17, error.RetryAfterSeconds);
        }

        using (ApiFactory.UserScope(ownerId))
        await using (var db = factory.CreateDbContextForUser(ownerId))
        {
            var user = await db.Users.SingleAsync(row => row.Id == ownerId, Ct);
            Assert.Equal(KeyTiers.Free, user.AppManagedKeyTier);
            Assert.NotNull(user.AppManagedKeyTierObservedAt);
        }
    }

    [Fact]
    public async Task Two_users_route_their_own_keys_on_text_and_live_provider_calls()
    {
        var handler = new FakeGeminiHttpHandler();
        handler.Respond = (request, _) =>
        {
            var url = request.RequestUri?.ToString() ?? string.Empty;
            if (url.Contains("/auth_tokens", StringComparison.Ordinal))
            {
                return FakeGeminiHttpHandler.Json(System.Net.HttpStatusCode.OK, """{"name":"auth_tokens/fake"}""");
            }

            return FakeGeminiHttpHandler.Json(
                System.Net.HttpStatusCode.OK,
                FakeGeminiHttpHandler.ModelReply("""{"ok":true}"""));
        };
        using var host = factory.WithGeminiTestBoundary(handler, null, ("Gemini:ApiKey", AppManagedKey));
        var now = DateTimeOffset.UtcNow;
        var userIds = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var keys = new[] { "AIza-user-one-key", "AIza-user-two-key" };
        var cipher = host.Services.GetRequiredService<IUserKeyCipher>();

        for (var index = 0; index < userIds.Length; index++)
        {
            var userId = userIds[index];
            var encrypted = cipher.Encrypt(userId, keys[index]);
            using (ApiFactory.UserScope(userId))
            await using (var db = factory.CreateDbContextForUser(userId))
            {
                await SeedUserAsync(db, new User
                {
                    Id = userId,
                    Email = $"two-user-route-{index}@example.test",
                    GoogleSubject = $"sub-two-user-route-{index}",
                    OnboardingCompletedAt = now,
                    CreatedAt = now,
                    UpdatedAt = now,
                });
                db.UserGeminiApiKeys.Add(new UserGeminiApiKey
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    Status = KeyStatuses.Active,
                    Ciphertext = encrypted.Ciphertext,
                    Nonce = encrypted.Nonce,
                    Tag = encrypted.Tag,
                    EncryptionKeyVersion = encrypted.KeyVersion,
                    KeyLast4 = keys[index][^4..],
                    Tier = KeyTiers.Unknown,
                    CreatedAt = now,
                    UpdatedAt = now,
                });
                await db.SaveChangesAsync(Ct);
            }
        }

        var schema = """{"type":"object","properties":{"ok":{"type":"boolean"}},"required":["ok"]}""";
        for (var index = 0; index < userIds.Length; index++)
        {
            using var scope = host.Services.CreateScope();
            using (ApiFactory.UserScope(userIds[index]))
            {
                var provider = scope.ServiceProvider.GetRequiredService<IGenerativeAIProvider>();
                await provider.GenerateStructuredAsync<TwoUserProbe>(
                    new StructuredRequest($"two-user-{index}", TaskAliases.TextEconomy, "system", "user", schema, null),
                    Ct);
            }

            using var liveScope = host.Services.CreateScope();
            using (ApiFactory.UserScope(userIds[index]))
            {
                var issuer = liveScope.ServiceProvider.GetRequiredService<ILiveTokenIssuer>();
                await issuer.IssueAsync(new LiveTokenRequest(Guid.NewGuid(), "test-live", "system"), Ct);
            }
        }

        var textCalls = handler.Calls.Where(call => call.Url.Contains(":generateContent", StringComparison.Ordinal)).ToList();
        var liveCalls = handler.Calls.Where(call => call.Url.Contains("/auth_tokens", StringComparison.Ordinal)).ToList();
        Assert.Equal(keys, textCalls.Select(call => call.ApiKey).ToArray());
        Assert.Equal(keys, liveCalls.Select(call => call.ApiKey).ToArray());
        Assert.DoesNotContain(handler.Calls, call => call.ApiKey == AppManagedKey);
    }

    private sealed record TwoUserProbe(bool Ok);

    private sealed record OwnerProbe(bool Ok);

    private static async Task SeedUserAsync(AppDbContext db, User user)
    {
        db.Users.Add(user);
        db.AppSettings.Add(new AppSettings
        {
            UserId = user.Id,
            ThemePreference = "system",
            MonthlyBudgetPhp = 1000m,
            DefaultDurationMinutes = 30,
            AiConsentAt = user.OnboardingCompletedAt,
            AiConsentVersion = user.OnboardingCompletedAt is null ? null : CurrentConsent,
            UpdatedAt = user.UpdatedAt,
        });
        db.DeveloperProfiles.Add(new DeveloperProfile
        {
            UserId = user.Id,
            DisplayName = "Test",
            CurrentRole = "Engineer",
            UpdatedAt = user.UpdatedAt,
        });
        await db.SaveChangesAsync(Ct);
    }
}
