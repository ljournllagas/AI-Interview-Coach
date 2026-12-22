using System.Net;
using System.Text;
using System.Text.Json;
using InterviewCoach.Application.Settings;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace InterviewCoach.IntegrationTests.Users;

[Collection("api")]
public sealed class UserKeySecurityTests(ApiFactory factory)
{
    private const string CurrentConsent = "2026-12-22-grounded-explainer";
    private const string PlaintextKey = "AIza-security-secret-9876";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Key_responses_logs_and_export_never_expose_plaintext_and_account_delete_removes_the_key()
    {
        var verifier = new FakeGeminiKeyVerifier();
        var logs = new CapturingLoggerProvider();
        using var host = factory.WithDocumentFakes(new FakeAiProvider(), new InMemoryDocumentStorage())
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IGeminiKeyVerifier>();
                    services.AddSingleton<IGeminiKeyVerifier>(verifier);
                });
                builder.ConfigureLogging(logging => logging.AddProvider(logs));
            });
        var (client, token) = await ApiClient.SignedInAsync(
            host,
            email: "key-security@example.test",
            completeOnboarding: false);

        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(client, HttpMethod.Put, "/api/v1/developer-profile", token,
            new { displayName = "Security User", currentRole = "Engineer" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ApiClient.SendAsync(client, HttpMethod.Put, "/api/v1/career-profile-selections", token,
            new { profileKeys = new[] { "dotnet-backend-engineer" }, primaryProfileKey = "dotnet-backend-engineer" })).StatusCode);
        var saveResponse = await ApiClient.SendAsync(client, HttpMethod.Put, "/api/v1/settings/gemini-key", token,
            new { apiKey = PlaintextKey });
        Assert.Equal(HttpStatusCode.OK, saveResponse.StatusCode);
        var saveBody = await saveResponse.Content.ReadAsStringAsync(Ct);
        Assert.Equal(HttpStatusCode.NoContent, (await ApiClient.SendAsync(client, HttpMethod.Post, "/api/v1/settings/consent", token,
            new { version = CurrentConsent })).StatusCode);

        await using var db = factory.CreateDbContext();
        var user = await db.Users.SingleAsync(row => row.Email == "key-security@example.test", Ct);
        byte[] ciphertext;
        byte[] nonce;
        byte[] tag;
        using (ApiFactory.UserScope(user.Id))
        await using (var userDb = factory.CreateDbContextForUser(user.Id))
        {
            var keyRow = await userDb.UserGeminiApiKeys.SingleAsync(Ct);
            Assert.Equal("active", keyRow.Status);
            Assert.NotNull(keyRow.Ciphertext);
            Assert.NotNull(keyRow.Nonce);
            Assert.NotNull(keyRow.Tag);
            ciphertext = keyRow.Ciphertext!;
            nonce = keyRow.Nonce!;
            tag = keyRow.Tag!;
            Assert.DoesNotContain(PlaintextKey, Encoding.UTF8.GetString(ciphertext), StringComparison.Ordinal);
        }

        var ciphertextBase64 = Convert.ToBase64String(ciphertext);
        var nonceBase64 = Convert.ToBase64String(nonce);
        var tagBase64 = Convert.ToBase64String(tag);
        var getBody = await (await client.GetAsync("/api/v1/settings/gemini-key", Ct)).Content.ReadAsStringAsync(Ct);
        var bootstrapBody = await (await client.GetAsync("/api/v1/bootstrap", Ct)).Content.ReadAsStringAsync(Ct);
        var exportResponse = await client.GetAsync("/api/v1/account/export", Ct);
        Assert.Equal(HttpStatusCode.OK, exportResponse.StatusCode);
        var exportBody = await exportResponse.Content.ReadAsStringAsync(Ct);

        var payloads = new[] { saveBody, getBody, bootstrapBody, exportBody };
        foreach (var payload in payloads)
        {
            Assert.DoesNotContain(PlaintextKey, payload, StringComparison.Ordinal);
            Assert.DoesNotContain(ciphertextBase64, payload, StringComparison.Ordinal);
            Assert.DoesNotContain(nonceBase64, payload, StringComparison.Ordinal);
            Assert.DoesNotContain(tagBase64, payload, StringComparison.Ordinal);
        }

        var exported = JsonDocument.Parse(exportBody).RootElement;
        var keyMetadata = exported.GetProperty("geminiKey");
        Assert.Equal("active", keyMetadata.GetProperty("state").GetString());
        Assert.Equal("personal", keyMetadata.GetProperty("source").GetString());
        Assert.Equal("••••••••9876", keyMetadata.GetProperty("maskedKey").GetString());
        Assert.False(keyMetadata.TryGetProperty("ciphertext", out _));
        Assert.False(keyMetadata.TryGetProperty("nonce", out _));
        Assert.False(keyMetadata.TryGetProperty("tag", out _));

        Assert.NotEmpty(logs.Messages);
        Assert.DoesNotContain(logs.Messages, message => message.Contains(PlaintextKey, StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Messages, message => message.Contains(ciphertextBase64, StringComparison.Ordinal));

        var deleted = await ApiClient.SendAsync(client, HttpMethod.Delete, "/api/v1/account", token, new { confirm = "DELETE" });
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/account/export", Ct)).StatusCode);

        await using var check = factory.CreateDbContext();
        Assert.False(await check.Users.AnyAsync(row => row.Id == user.Id, Ct));
        Assert.False(await check.UserGeminiApiKeys.IgnoreQueryFilters().AnyAsync(row => row.UserId == user.Id, Ct));
        Assert.DoesNotContain(logs.Messages, message => message.Contains(PlaintextKey, StringComparison.Ordinal));
    }
}
