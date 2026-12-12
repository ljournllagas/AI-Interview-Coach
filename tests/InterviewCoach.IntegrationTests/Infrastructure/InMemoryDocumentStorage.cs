using System.Collections.Concurrent;
using InterviewCoach.Application.Documents;

namespace InterviewCoach.IntegrationTests.Infrastructure;

public sealed class InMemoryDocumentStorage : IDocumentStorage
{
    public ConcurrentDictionary<string, byte[]> Objects { get; } = new();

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
        Objects.TryRemove(key, out _);

        return Task.CompletedTask;
    }

    public static string KeyFromUrl(string url) => new Uri(url).AbsolutePath.TrimStart('/');
}
