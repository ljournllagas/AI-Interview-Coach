using System.Security.Cryptography;
using System.Text;

namespace InterviewCoach.Infrastructure.Security;

public sealed class AesGcmUserKeyCipher(UserKeyEncryptionOptions options) : IUserKeyCipher
{
    private const int NonceSize = 12;
    private const int TagSize = 16;

    public EncryptedKey Encrypt(Guid userId, string plaintext)
    {
        var key = options.GetKey(options.ActiveVersion);
        var plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var ciphertext = new byte[plaintextBytes.Length];
        var tag = new byte[TagSize];
        using (var aes = new AesGcm(key, TagSize))
        {
            aes.Encrypt(nonce, plaintextBytes, ciphertext, tag, AssociatedData(userId));
        }

        return new EncryptedKey(ciphertext, nonce, tag, options.ActiveVersion);
    }

    public string Decrypt(Guid userId, EncryptedKey encrypted)
    {
        var key = options.GetKey(encrypted.KeyVersion);
        var plaintext = new byte[encrypted.Ciphertext.Length];
        using (var aes = new AesGcm(key, TagSize))
        {
            aes.Decrypt(
                encrypted.Nonce,
                encrypted.Ciphertext,
                encrypted.Tag,
                plaintext,
                AssociatedData(userId));
        }

        return Encoding.UTF8.GetString(plaintext);
    }

    public bool NeedsUpgrade(EncryptedKey encrypted) => encrypted.KeyVersion != options.ActiveVersion;

    private static byte[] AssociatedData(Guid userId) =>
        Encoding.UTF8.GetBytes("user-gemini-key:" + userId.ToString("D"));
}
