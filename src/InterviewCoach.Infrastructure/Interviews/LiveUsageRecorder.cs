using InterviewCoach.Application.Ai;
using InterviewCoach.Application.Diagnostics;
using InterviewCoach.Application.Interviews;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Interviews;

public sealed class LiveUsageRecorder(
    AppDbContext db,
    IUsageLedger ledger,
    GeminiOptions gemini,
    IVoiceEventLog voiceLog)
{
    public const string TaskAlias = "gemini.live.voice";

    public async Task<bool> RecordAsync(Interview interview, LiveUsageInput usage, CancellationToken ct)
    {
        var inputTokens = Math.Max(0, usage.InputTokens);
        var outputTokens = Math.Max(0, usage.OutputTokens);
        if (inputTokens == 0 && outputTokens == 0)
        {
            return false;
        }

        if (!Guid.TryParse(usage.UsageId, out _))
        {
            return false;
        }

        var operationId = $"interview:{interview.Id}:live:{usage.UsageId}";
        if (await db.AiUsageLedger.AnyAsync(entry => entry.OperationId == operationId, ct))
        {
            return false;
        }

        var modelId = string.IsNullOrWhiteSpace(interview.LiveModelId) ? gemini.LiveModelId : interview.LiveModelId;
        await ledger.RecordAsync(
            new UsageRecord(operationId, TaskAlias, modelId, inputTokens, outputTokens, 0, """{"source":"live"}"""),
            ct);
        voiceLog.Write(
            "api",
            "info",
            "voice.api.usage.recorded",
            new
            {
                interviewId = interview.Id,
                usageId = usage.UsageId,
                modelId,
                inputTokens,
                outputTokens,
            });
        return true;
    }
}
