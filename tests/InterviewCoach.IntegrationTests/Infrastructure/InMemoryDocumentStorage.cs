using System.Collections.Concurrent;
using InterviewCoach.Application.Documents;

namespace InterviewCoach.IntegrationTests.Infrastructure;

public sealed class InMemoryDocumentStorage : IDocumentStorage
{
    public ConcurrentDictionary<string, byte[]> Objects { get; } = new();

    /// <summary>Whole-storage failure, so a generated key fails too.</summary>
    public bool FailWrites { get; set; }

    /// <summary>Whole-storage failure, so a generated key fails too.</summary>
    public bool FailDeletes { get; set; }

    public PresignedUpload CreateUploadUrl(string key, string contentType, TimeSpan lifetime) =>
        new($"https://r2.test/{key}", DateTimeOffset.UtcNow.Add(lifetime));

    public Task<StoredObject?> ReadAsync(string key, long maxBytes, CancellationToken cancellationToken)
    {
        if (!Objects.TryGetValue(key, out var content))
        {
            return Task.FromResult<StoredObject?>(null);
        }

        return Task.FromResult<StoredObject?>(
            new StoredObject(content.Length, content.Length > maxBytes ? null : content.ToArray()));
    }

    public Task WriteAsync(string key, byte[] content, string contentType, CancellationToken cancellationToken)
    {
        if (FailWrites)
        {
            throw new InvalidOperationException("Document storage write failed.");
        }

        Objects[key] = content.ToArray();

        return Task.CompletedTask;
    }

    public Task CopyAsync(string sourceKey, string destinationKey, CancellationToken cancellationToken)
    {
        if (Objects.TryGetValue(sourceKey, out var content))
        {
            Objects[destinationKey] = content.ToArray();
        }

        return Task.CompletedTask;
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        if (FailDeletes)
        {
            throw new InvalidOperationException("Document storage delete failed.");
        }

        Objects.TryRemove(key, out _);

        return Task.CompletedTask;
    }

    public static string KeyFromUrl(string url) => new Uri(url).AbsolutePath.TrimStart('/');
}
