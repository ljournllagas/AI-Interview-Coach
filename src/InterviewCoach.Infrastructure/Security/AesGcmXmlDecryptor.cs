using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.Infrastructure.Security;

public sealed class AesGcmXmlDecryptor(IServiceProvider services) : IXmlDecryptor
{
    private const int TagSize = 16;

    private readonly IConfiguration _configuration = services.GetRequiredService<IConfiguration>();

    public XElement Decrypt(XElement encryptedElement)
    {
        ArgumentNullException.ThrowIfNull(encryptedElement);

        var key = DataProtectionSetup.ReadKey(_configuration)
            ?? throw new InvalidOperationException("DataProtection:KeyEncryptionKey is not configured.");

        var nonce = Convert.FromBase64String(encryptedElement.Attribute("nonce")?.Value ?? string.Empty);
        var tag = Convert.FromBase64String(encryptedElement.Attribute("tag")?.Value ?? string.Empty);
        var ciphertext = Convert.FromBase64String(encryptedElement.Value);
        var plaintext = new byte[ciphertext.Length];

        using (var aes = new AesGcm(key, TagSize))
        {
            aes.Decrypt(nonce, ciphertext, tag, plaintext);
        }

        return XElement.Parse(Encoding.UTF8.GetString(plaintext));
    }
}
