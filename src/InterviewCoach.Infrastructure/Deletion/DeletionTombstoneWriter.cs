using System.Text.Json;
using InterviewCoach.Application.Documents;

namespace InterviewCoach.Infrastructure.Deletion;

// Writes only the R2 ledger object; DeletionService mirrors it into deletion_tombstones (R2).
public sealed class DeletionTombstoneWriter(IDocumentStorage storage, TimeProvider clock)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<(Guid TombstoneId, string Key)> WriteAsync(
        string segment,
        string entityType,
        string entityId,
        Guid userId,
        CancellationToken ct)
    {
        var deletedAt = clock.GetUtcNow();
        var key = $"deletion-ledger/{deletedAt:yyyy}/{deletedAt:MM}/{segment}/{entityId}.json";
        var payload = JsonSerializer.SerializeToUtf8Bytes(
            new { entityType, entityId, userId, deletedAt },
            JsonOptions);
        await storage.WriteAsync(key, payload, "application/json", ct);
        return (Guid.NewGuid(), key);
    }
}
