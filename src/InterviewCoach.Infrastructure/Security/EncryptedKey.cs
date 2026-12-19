namespace InterviewCoach.Infrastructure.Security;

public sealed record EncryptedKey(byte[] Ciphertext, byte[] Nonce, byte[] Tag, int KeyVersion);
