using InterviewCoach.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.Infrastructure.Security;

public static class DataProtectionSetup
{
    public static IServiceCollection AddKeyRing(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDataProtection()
            .SetApplicationName("InterviewCoach")
            .PersistKeysToDbContext<AppDbContext>();

        var key = ReadKey(configuration);
        if (key is not null)
        {
            services.Configure<KeyManagementOptions>(options => options.XmlEncryptor = new AesGcmXmlEncryptor(key));
        }

        return services;
    }

    public static byte[]? ReadKey(IConfiguration configuration)
    {
        var value = configuration["DataProtection:KeyEncryptionKey"];
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        byte[] key;
        try
        {
            key = Convert.FromBase64String(value);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("DataProtection:KeyEncryptionKey must be base64-encoded.");
        }

        return key.Length == 32
            ? key
            : throw new InvalidOperationException("DataProtection:KeyEncryptionKey must be 32 bytes.");
    }
}
