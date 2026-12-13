namespace InterviewCoach.Application.Interviews;

public sealed record TranscriptSegmentBatch(
    IReadOnlyList<TranscriptSegmentInput>? Segments,
    LiveUsageInput? Usage = null);

public sealed record TranscriptSegmentInput(
    string? SegmentId,
    int TurnIndex,
    string? Direction,
    int Sequence,
    string? Text,
    bool Final);

public sealed record LiveUsageInput(string? UsageId, long InputTokens, long OutputTokens);

public sealed record TranscriptSegmentResponse(InterviewEnvelope Envelope, string? VoiceContext);
