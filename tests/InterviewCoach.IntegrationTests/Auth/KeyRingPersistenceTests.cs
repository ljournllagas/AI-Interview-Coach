using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InterviewCoach.IntegrationTests.Auth;

[Collection("api")]
public sealed class KeyRingPersistenceTests(ApiFactory factory)
{
    private static readonly string Key = Convert.ToBase64String(new byte[32]);

    [Fact]
    public async Task Keys_survive_new_host_instance()
    {
        using var first = factory.WithConfig(("DataProtection:KeyEncryptionKey", Key));
        var protectedPayload = Protect(first, "payload");

        using var second = factory.WithConfig(("DataProtection:KeyEncryptionKey", Key));
        Assert.Equal("payload", Unprotect(second, protectedPayload));

        await using var db = factory.CreateDbContext();
        var xml = await db.DataProtectionKeys.Select(key => key.Xml).FirstAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain("<masterKey", xml);
    }

    private static string Protect(WebApplicationFactory<Program> host, string value) =>
        host.Services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector(nameof(KeyRingPersistenceTests))
            .Protect(value);

    private static string Unprotect(WebApplicationFactory<Program> host, string value) =>
        host.Services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector(nameof(KeyRingPersistenceTests))
            .Unprotect(value);
}
