using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;

namespace InterviewCoach.Infrastructure.Security;

public sealed class UserKeyEncryptionOptions
{
    public int ActiveVersion { get; set; }

    public Dictionary<string, string> Keys { get; set; } = [];

    public static UserKeyEncryptionOptions FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection("UserKeyEncryption");
        return new UserKeyEncryptionOptions
        {
            ActiveVersion = int.TryParse(section["ActiveVersion"], out var version) ? version : 0,
            Keys = section.GetSection("Keys").GetChildren()
                .ToDictionary(child => child.Key, child => child.Value ?? string.Empty),
        };
    }

    public byte[] GetKey(int version)
    {
        if (!Keys.TryGetValue(version.ToString(System.Globalization.CultureInfo.InvariantCulture), out var encoded)
            || string.IsNullOrWhiteSpace(encoded))
        {
            throw new InvalidOperationException($"Encryption key version {version} is not configured.");
        }

        try
        {
            var bytes = Convert.FromBase64String(encoded);
            return bytes.Length == 32
                ? bytes
                : throw new InvalidOperationException($"Encryption key version {version} must be 32 bytes.");
        }
        catch (FormatException)
        {
            throw new InvalidOperationException($"Encryption key version {version} must be base64-encoded.");
        }
    }

    public bool IsValid(out string? error)
    {
        error = null;
        if (ActiveVersion <= 0)
        {
            error = "UserKeyEncryption:ActiveVersion must be a positive integer.";
            return false;
        }

        if (!Keys.TryGetValue(
                ActiveVersion.ToString(System.Globalization.CultureInfo.InvariantCulture),
                out var encoded)
            || string.IsNullOrWhiteSpace(encoded))
        {
            error = $"UserKeyEncryption:Keys:{ActiveVersion} is required.";
            return false;
        }

        try
        {
            if (Convert.FromBase64String(encoded).Length != 32)
            {
                error = $"UserKeyEncryption:Keys:{ActiveVersion} must be 32 bytes.";
                return false;
            }
        }
        catch (FormatException)
        {
            error = $"UserKeyEncryption:Keys:{ActiveVersion} must be base64-encoded.";
            return false;
        }

        return true;
    }
}
