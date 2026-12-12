namespace InterviewCoach.Application.Documents;

public interface IDocumentStorage
{
    PresignedUpload CreateUploadUrl(string key, string contentType, TimeSpan lifetime);

    Task<StoredObject?> ReadAsync(string key, long maxBytes, CancellationToken cancellationToken);

    Task WriteAsync(string key, byte[] content, string contentType, CancellationToken cancellationToken);

    Task CopyAsync(string sourceKey, string destinationKey, CancellationToken cancellationToken);

    Task DeleteAsync(string key, CancellationToken cancellationToken);
}

public sealed record PresignedUpload(string Url, DateTimeOffset ExpiresAt);

public sealed record StoredObject(long SizeBytes, byte[]? Content);
