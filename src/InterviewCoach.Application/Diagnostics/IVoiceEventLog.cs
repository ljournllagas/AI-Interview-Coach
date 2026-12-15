namespace InterviewCoach.Application.Diagnostics;

/// <summary>Writes one flat structured voice diagnostic event to the operational log stream.</summary>
public interface IVoiceEventLog
{
    void Write(
        string source,
        string level,
        string eventName,
        object fields,
        Exception? exception = null,
        DateTimeOffset? timestamp = null);
}
