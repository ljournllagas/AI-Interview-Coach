using InterviewCoach.Application.Audit;
using InterviewCoach.Application.Auth;
using InterviewCoach.Domain.Audit;
using InterviewCoach.Infrastructure.Persistence;
using System.Text.Json;

namespace InterviewCoach.Infrastructure.Audit;

public sealed class AuditLog(AppDbContext db, ICurrentUser currentUser) : IAuditLog
{
    public async Task RecordAsync(
        string eventType,
        IReadOnlyDictionary<string, string>? metadata,
        CancellationToken cancellationToken,
        Guid? userId = null)
    {
        db.AuditEvents.Add(new AuditEvent
        {
            EventType = eventType,
            Metadata = metadata is null ? "{}" : JsonSerializer.Serialize(metadata),
            UserId = userId ?? currentUser.UserId,
        });

        await db.SaveChangesAsync(cancellationToken);
    }
}
