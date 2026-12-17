using System.Collections.Concurrent;
using InterviewCoach.Application.Documents;

namespace InterviewCoach.Api.Testing;

public sealed class InMemoryTestDocumentStorage : IDocumentStorage
{
    private readonly ConcurrentDictionary<string, byte[]> _objects = new(StringComparer.Ordinal);

    public PresignedUpload CreateUploadUrl(string key, string contentType, TimeSpan lifetime) =>
        new($"https://test-r2.local/{key}", DateTimeOffset.UtcNow.Add(lifetime));

    public Task<StoredObject?> ReadAsync(string key, long maxBytes, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_objects.TryGetValue(key, out var content))
        {
            return Task.FromResult<StoredObject?>(null);
        }

        return Task.FromResult<StoredObject?>(
            new StoredObject(content.Length, content.Length > maxBytes ? null : content.ToArray()));
    }

    public Task WriteAsync(string key, byte[] content, string contentType, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _objects[key] = content.ToArray();
        return Task.CompletedTask;
    }

    public Task CopyAsync(string sourceKey, string destinationKey, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_objects.TryGetValue(sourceKey, out var content))
        {
            _objects[destinationKey] = content.ToArray();
        }

        return Task.CompletedTask;
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _objects.TryRemove(key, out _);
        return Task.CompletedTask;
    }

    public void Reset() => _objects.Clear();
}
