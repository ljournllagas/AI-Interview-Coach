using InterviewCoach.Application.Ai;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Documents;

public sealed record AnalysisFlowResult(AiException? KeptError);

public sealed class AnalysisFlow(AppDbContext db, DocumentAnalyzer analyzer, TimeProvider time)
{
    public async Task<AnalysisFlowResult> AnalyzeLatestAsync<TVersion>(
        string kind,
        TVersion latest,
        string text,
        string parserVersion,
        bool force,
        Func<CancellationToken, Task<TVersion>> copyLatest,
        Action<TVersion>? onCompleted,
        CancellationToken ct)
        where TVersion : class, IAnalysedVersion
    {
        var keep = CopyOnWrite.HasCompletedAnalysisFor(latest, TextHash.Compute(text));

        // R16: a completed analysis for this text is never overwritten by pending.
        if (!keep && latest.UsedAt is null)
        {
            ResetForNewText(latest, text, time.GetUtcNow());
            await db.SaveChangesAsync(ct);
        }

        var run = await analyzer.RunAsync(kind, text, parserVersion, useCache: !force, ct);

        if (!run.Succeeded)
        {
            if (keep)
            {
                return new AnalysisFlowResult(run.Error);
            }

            // Used rows are never edited in place, so a failed run leaves them unchanged (Ruling b).
            if (latest.UsedAt is not null)
            {
                return new AnalysisFlowResult(null);
            }

            latest.AnalysisStatus = run.FailureStatus;
            latest.UpdatedAt = time.GetUtcNow();
            await db.SaveChangesAsync(ct);

            return new AnalysisFlowResult(null);
        }

        // R14: a used version only gets the run through a copy, and only once the run succeeded.
        var target = latest.UsedAt is null ? latest : await copyLatest(ct);
        target.Analysis = run.AnalysisJson;
        target.AnalysisEdited = run.Edited;
        target.AnalysisStatus = AnalysisStatuses.Completed;
        target.TextHash = run.Key.TextHash;
        target.ParserVersion = run.Key.ParserVersion;
        target.PromptVersion = run.Key.PromptVersion;
        target.ModelId = run.Key.ModelId;
        target.UpdatedAt = time.GetUtcNow();
        onCompleted?.Invoke(target);
        await db.SaveChangesAsync(ct);

        return new AnalysisFlowResult(null);
    }

    public static void ResetForNewText(IAnalysedVersion version, string text, DateTimeOffset now)
    {
        version.TextHash = TextHash.Compute(text);
        version.Analysis = null;
        version.AnalysisEdited = false;
        version.AnalysisStatus = AnalysisStatuses.Pending;
        version.ParserVersion = null;
        version.PromptVersion = null;
        version.ModelId = null;
        version.UpdatedAt = now;
    }
}
