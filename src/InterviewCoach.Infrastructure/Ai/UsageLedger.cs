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

    public async Task<Guid> ReserveAsync(ReservationWrite reservation, CancellationToken cancellationToken)
    {
        var userId = db.RequireUserId();
        return (await db.Database.SqlQuery<Guid>(
            $"""
            INSERT INTO ai_usage_ledger (
                id, user_id, operation_id, task_alias, provider, model_id, input_tokens, output_tokens,
                thinking_tokens, estimated_cost_usd, fx_php_per_usd, estimated_cost_php,
                reservation_status, rate_card_version, usage_metadata, created_at, reconciled_at)
            VALUES ({reservation.EntryId}, {userId}, {reservation.OperationId}, {InterviewBudget.ReservationTaskAlias},
                'google_gemini', {reservation.ModelId}, 0, 0, 0, {reservation.EstimatedUsd},
                {reservation.FxPhpPerUsd}, {reservation.EstimatedPhp}, 'reserved',
                {reservation.RateCardVersion}, {reservation.UsageMetadataJson}::jsonb, {clock.GetUtcNow()}, NULL)
            ON CONFLICT (user_id, operation_id) DO UPDATE SET operation_id = EXCLUDED.operation_id
            RETURNING id
            """).ToListAsync(cancellationToken)).Single();
    }

    public async Task ReReserveAsync(ReservationWrite reservation, CancellationToken cancellationToken)
    {
        var userId = db.RequireUserId();
        await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE ai_usage_ledger
            SET reservation_status = 'reserved',
                estimated_cost_usd = {reservation.EstimatedUsd},
                estimated_cost_php = {reservation.EstimatedPhp},
                fx_php_per_usd = {reservation.FxPhpPerUsd},
                rate_card_version = {reservation.RateCardVersion},
                reconciled_at = NULL
            WHERE id = {reservation.EntryId} AND user_id = {userId}
            """,
            cancellationToken);
    }

    public async Task ReleaseAsync(Guid entryId, decimal actualPhp, CancellationToken cancellationToken)
    {
        var userId = db.RequireUserId();
        await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE ai_usage_ledger
            SET reservation_status = 'released', actual_cost_php = {actualPhp}, reconciled_at = {clock.GetUtcNow()}
            WHERE id = {entryId} AND user_id = {userId}
            """,
            cancellationToken);
    }

    public async Task ReconcileAsync(Guid entryId, decimal actualPhp, CancellationToken cancellationToken)
    {
        var userId = db.RequireUserId();
        await db.Database.ExecuteSqlAsync(
            $"""
            UPDATE ai_usage_ledger
            SET reservation_status = CASE WHEN reservation_status = 'released' THEN 'released' ELSE 'reconciled' END,
                actual_cost_php = {actualPhp},
                reconciled_at = {clock.GetUtcNow()}
            WHERE id = {entryId} AND user_id = {userId}
            """,
            cancellationToken);
    }

    public async Task RecordAsync(UsageRecord record, CancellationToken cancellationToken)
    {
        var userId = db.RequireUserId();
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
                // ON CONFLICT keeps a retried or concurrent write for one user and operation_id at one row (R31).
                await db.Database.ExecuteSqlAsync(
                    $"""
                    INSERT INTO ai_usage_ledger (
                        user_id, operation_id, task_alias, provider, model_id, input_tokens, output_tokens,
                        thinking_tokens, estimated_cost_usd, fx_php_per_usd, estimated_cost_php,
                        reservation_status, rate_card_version, usage_metadata, created_at, reconciled_at)
                    VALUES ({userId}, {record.OperationId}, {record.TaskAlias}, 'google_gemini', {record.ModelId},
                        {record.InputTokens}, {record.OutputTokens}, {record.ThinkingTokens}, {usd}, {fx}, {usd * fx},
                        'reconciled', {rateCardVersion}, {record.UsageMetadataJson}::jsonb, {now}, {now})
                    ON CONFLICT (user_id, operation_id) DO NOTHING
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
