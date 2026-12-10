using System.Globalization;
using InterviewCoach.Application.Ai;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace InterviewCoach.Infrastructure.Ai;

public sealed class UsageLedger(
    AppDbContext db,
    RateCard rateCard,
    IConfiguration configuration,
    TimeProvider clock) : IUsageLedger
{
    private const int MaxRetries = 3;

    public async Task RecordAsync(UsageRecord record, CancellationToken cancellationToken)
    {
        var (usd, rateCardVersion) = rateCard.Estimate(
            record.ModelId,
            record.InputTokens,
            record.OutputTokens,
            record.ThinkingTokens);
        var fx = decimal.TryParse(
            configuration["AiBudget:FxPhpPerUsd"],
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out var parsedFx)
            ? parsedFx
            : 0m;
        var now = clock.GetUtcNow();

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                // ON CONFLICT keeps a retried or concurrent write for one operation_id at one row (R31).
                await db.Database.ExecuteSqlAsync(
                    $"""
                    INSERT INTO ai_usage_ledger (
                        operation_id, task_alias, provider, model_id, input_tokens, output_tokens,
                        thinking_tokens, estimated_cost_usd, fx_php_per_usd, estimated_cost_php,
                        reservation_status, rate_card_version, usage_metadata, created_at, reconciled_at)
                    VALUES ({record.OperationId}, {record.TaskAlias}, 'google_gemini', {record.ModelId},
                        {record.InputTokens}, {record.OutputTokens}, {record.ThinkingTokens}, {usd}, {fx}, {usd * fx},
                        'reconciled', {rateCardVersion}, {record.UsageMetadataJson}::jsonb, {now}, {now})
                    ON CONFLICT (operation_id) DO NOTHING
                    """,
                    cancellationToken);
                return;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception) when (attempt <= MaxRetries)
            {
                // Transient write failure: the caller still returns the AI result after the last attempt (R32).
            }
        }
    }
}
