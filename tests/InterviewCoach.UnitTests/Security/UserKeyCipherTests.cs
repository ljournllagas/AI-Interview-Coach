using System.Security.Cryptography;
using InterviewCoach.Infrastructure.Security;
using Microsoft.Extensions.Configuration;

namespace InterviewCoach.UnitTests.Security;

public sealed class UserKeyCipherTests
{
    private static UserKeyEncryptionOptions Options(int activeVersion = 2, bool includeOld = true)
    {
        var keys = new Dictionary<string, string>
        {
            ["2"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        };
        if (includeOld)
        {
            keys["1"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        }

        return new UserKeyEncryptionOptions { ActiveVersion = activeVersion, Keys = keys };
    }

    [Fact]
    public void Encrypt_round_trips_and_ciphertext_does_not_contain_plaintext()
    {
        var options = Options();
        var cipher = new AesGcmUserKeyCipher(options);
        var userId = Guid.NewGuid();
        const string plaintext = "AIza-secret-key-1234";

        var encrypted = cipher.Encrypt(userId, plaintext);

        Assert.Equal(2, encrypted.KeyVersion);
        Assert.Equal(12, encrypted.Nonce.Length);
        Assert.Equal(16, encrypted.Tag.Length);
        Assert.DoesNotContain(plaintext, System.Text.Encoding.UTF8.GetString(encrypted.Ciphertext));
        Assert.Equal(plaintext, cipher.Decrypt(userId, encrypted));
        Assert.False(cipher.NeedsUpgrade(encrypted));
    }

    [Fact]
    public void Decrypt_with_another_user_id_or_tampered_ciphertext_fails()
    {
        var options = Options();
        var cipher = new AesGcmUserKeyCipher(options);
        var userId = Guid.NewGuid();
        var encrypted = cipher.Encrypt(userId, "AIza-secret-key-1234");

        Assert.ThrowsAny<CryptographicException>(() => cipher.Decrypt(Guid.NewGuid(), encrypted));

        var tampered = encrypted with { Ciphertext = [.. encrypted.Ciphertext] };
        tampered.Ciphertext[0] ^= 0xFF;
        Assert.ThrowsAny<CryptographicException>(() => cipher.Decrypt(userId, tampered));
    }

    [Fact]
    public void Old_version_key_decrypts_and_needs_upgrade()
    {
        var oldKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var oldOptions = new UserKeyEncryptionOptions
        {
            ActiveVersion = 1,
            Keys = new Dictionary<string, string> { ["1"] = oldKey },
        };
        var oldCipher = new AesGcmUserKeyCipher(oldOptions);
        var userId = Guid.NewGuid();
        var encrypted = oldCipher.Encrypt(userId, "AIza-old-key");

        var rotated = new UserKeyEncryptionOptions
        {
            ActiveVersion = 2,
            Keys = new Dictionary<string, string>
            {
                ["1"] = oldKey,
                ["2"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            },
        };
        var rotatedCipher = new AesGcmUserKeyCipher(rotated);

        Assert.True(rotatedCipher.NeedsUpgrade(encrypted));
        Assert.Equal("AIza-old-key", rotatedCipher.Decrypt(userId, encrypted));
        var upgraded = rotatedCipher.Encrypt(userId, "AIza-old-key");
        Assert.Equal(2, upgraded.KeyVersion);
        Assert.False(rotatedCipher.NeedsUpgrade(upgraded));
    }

    [Fact]
    public void Options_validate_active_version_and_32_byte_base64_key()
    {
        var valid = Options();
        Assert.True(valid.IsValid(out _));

        var badVersion = Options(activeVersion: 0);
        Assert.False(badVersion.IsValid(out var versionError));
        Assert.Contains("ActiveVersion", versionError);

        var missingKey = new UserKeyEncryptionOptions { ActiveVersion = 2, Keys = [] };
        Assert.False(missingKey.IsValid(out _));

        var shortKey = new UserKeyEncryptionOptions
        {
            ActiveVersion = 1,
            Keys = new Dictionary<string, string> { ["1"] = Convert.ToBase64String(new byte[16]) },
        };
        Assert.False(shortKey.IsValid(out _));

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["UserKeyEncryption:ActiveVersion"] = "3",
                ["UserKeyEncryption:Keys:3"] = Convert.ToBase64String(new byte[32]),
            })
            .Build();
        var fromConfig = UserKeyEncryptionOptions.FromConfiguration(config);
        Assert.Equal(3, fromConfig.ActiveVersion);
        Assert.True(fromConfig.IsValid(out _));
    }
}
