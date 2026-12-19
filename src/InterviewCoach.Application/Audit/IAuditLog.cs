namespace InterviewCoach.Application.Audit;

public interface IAuditLog
{
    Task RecordAsync(
        string eventType,
        IReadOnlyDictionary<string, string>? metadata,
        CancellationToken cancellationToken,
        Guid? userId = null);
}
