using InterviewCoach.Application.Audit;
using InterviewCoach.Domain.Audit;
using InterviewCoach.Infrastructure.Persistence;
using System.Text.Json;

namespace InterviewCoach.Infrastructure.Audit;

public sealed class AuditLog(AppDbContext db) : IAuditLog
{
    public async Task RecordAsync(
        string eventType,
        IReadOnlyDictionary<string, string>? metadata,
        CancellationToken cancellationToken)
    {
        db.AuditEvents.Add(new AuditEvent
        {
            EventType = eventType,
            Metadata = metadata is null ? "{}" : JsonSerializer.Serialize(metadata),
        });

        await db.SaveChangesAsync(cancellationToken);
    }
}
