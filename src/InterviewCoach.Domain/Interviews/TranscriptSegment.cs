using InterviewCoach.Domain.Users;

namespace InterviewCoach.Domain.Interviews;

public sealed class TranscriptSegment : IUserOwned
{
    public Guid UserId { get; set; }

    public Guid Id { get; set; }

    public Guid InterviewId { get; set; }

    public Guid SegmentId { get; set; }

    public int TurnIndex { get; set; }

    public string Direction { get; set; } = string.Empty;

    public int Sequence { get; set; }

    public string Text { get; set; } = string.Empty;

    public bool IsFinal { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

