using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace InterviewCoach.Infrastructure.Documents;

public sealed record UploadTicket(
    Guid UploadId,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Sha256,
    Guid? ResumeId);

public sealed class UploadTokens(IDataProtectionProvider provider)
{
    private const string Purpose = "InterviewCoach.Documents.UploadIntent.v1";

    private readonly ITimeLimitedDataProtector protector =
        provider.CreateProtector(Purpose).ToTimeLimitedDataProtector();

    public string Create(UploadTicket ticket, DateTimeOffset expiresAt) =>
        protector.Protect(JsonSerializer.Serialize(ticket, JsonSerializerOptions.Web), expiresAt);

    public UploadTicket? Read(string token)
    {
        try
        {
            return JsonSerializer.Deserialize<UploadTicket>(protector.Unprotect(token), JsonSerializerOptions.Web);
        }
        catch (CryptographicException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
