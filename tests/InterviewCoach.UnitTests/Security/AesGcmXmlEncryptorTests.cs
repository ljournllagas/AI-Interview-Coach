using System.Security.Cryptography;
using System.Xml.Linq;
using InterviewCoach.Infrastructure.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.UnitTests.Security;

public sealed class AesGcmXmlEncryptorTests
{
    [Fact]
    public void Round_trips_and_ciphertext_hides_key()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var encryptor = new AesGcmXmlEncryptor(key);

        var plaintext = XElement.Parse("<key><secret>abc</secret></key>");

        var encrypted = encryptor.Encrypt(plaintext);
        Assert.DoesNotContain("abc", encrypted.EncryptedElement.ToString(SaveOptions.DisableFormatting));

        var decryptor = new AesGcmXmlDecryptor(ServiceProvider(key));
        var decrypted = decryptor.Decrypt(encrypted.EncryptedElement);

        Assert.Equal("<key><secret>abc</secret></key>", decrypted.ToString(SaveOptions.DisableFormatting));
    }

    private static IServiceProvider ServiceProvider(byte[] key)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DataProtection:KeyEncryptionKey"] = Convert.ToBase64String(key),
            })
            .Build();

        return new ServiceCollection()
            .AddSingleton<IConfiguration>(configuration)
            .BuildServiceProvider();
    }
}
