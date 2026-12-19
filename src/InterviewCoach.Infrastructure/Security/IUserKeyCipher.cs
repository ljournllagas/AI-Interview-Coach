namespace InterviewCoach.Infrastructure.Security;

public interface IUserKeyCipher
{
    EncryptedKey Encrypt(Guid userId, string plaintext);

    string Decrypt(Guid userId, EncryptedKey encrypted);

    bool NeedsUpgrade(EncryptedKey encrypted);
}
