using System.Text.Json;
using InterviewCoach.Application.Documents;
using InterviewCoach.Infrastructure.Deletion;

namespace InterviewCoach.UnitTests.Deletion;

public sealed class DeletionTombstoneWriterTests
{
    private static readonly DateTimeOffset Now = new(2027, 3, 5, 10, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task WriteAsync_writes_the_dated_typed_key_and_id_only_json()
    {
        var storage = new RecordingStorage();
        var writer = new DeletionTombstoneWriter(storage, new FixedClock(Now));
        var entityId = Guid.NewGuid().ToString();
        var userId = Guid.NewGuid();

        var (tombstoneId, key) = await writer.WriteAsync(
            "interviews", "interview", entityId, userId, TestContext.Current.CancellationToken);

        Assert.NotEqual(Guid.Empty, tombstoneId);
        Assert.Equal($"deletion-ledger/2027/03/interviews/{entityId}.json", key);
        Assert.Equal("application/json", storage.ContentType);
        using var payload = JsonDocument.Parse(Assert.Single(storage.Writes).Value);
        var names = payload.RootElement.EnumerateObject().Select(property => property.Name).ToArray();
        Assert.Equal(["entityType", "entityId", "userId", "deletedAt"], names);
        Assert.Equal("interview", payload.RootElement.GetProperty("entityType").GetString());
        Assert.Equal(entityId, payload.RootElement.GetProperty("entityId").GetString());
        Assert.Equal(userId, payload.RootElement.GetProperty("userId").GetGuid());
        Assert.Equal(Now, payload.RootElement.GetProperty("deletedAt").GetDateTimeOffset());
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class RecordingStorage : IDocumentStorage
    {
        public Dictionary<string, byte[]> Writes { get; } = [];

        public string? ContentType { get; private set; }

        public PresignedUpload CreateUploadUrl(string key, string contentType, TimeSpan lifetime) => null!;

        public Task<StoredObject?> ReadAsync(string key, long maxBytes, CancellationToken cancellationToken) =>
            Task.FromResult<StoredObject?>(null);

        public Task WriteAsync(string key, byte[] content, string contentType, CancellationToken cancellationToken)
        {
            Writes[key] = content;
            ContentType = contentType;
            return Task.CompletedTask;
        }

        public Task CopyAsync(string sourceKey, string destinationKey, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task DeleteAsync(string key, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
