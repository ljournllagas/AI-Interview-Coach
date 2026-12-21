using InterviewCoach.Application.Ai;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Infrastructure.Ai;

public sealed record BudgetStatus(
    decimal CapPhp,
    decimal SpentPhp,
    decimal ReservedPhp,
    decimal RemainingPhp,
    bool Warning);

// Monthly cap plus the one reservation row per Interview (R4).
public sealed class InterviewBudget(
    AppDbContext db,
    IUsageLedger ledger,
    AiBudgetOptions options,
    GeminiOptions gemini,
    RateCard rateCard,
    TimeProvider clock)
{
    public const string ReservationTaskAlias = "interview.reservation";

    // The Philippines has no daylight saving, so a fixed +08:00 month is exact.
    private static readonly TimeSpan ManilaOffset = TimeSpan.FromHours(8);

    public async Task<BudgetStatus> GetStatusAsync(CancellationToken ct)
    {
        var cap = await db.AppSettings.Select(settings => settings.MonthlyBudgetPhp).FirstAsync(ct);
        var (start, end) = ManilaMonth(clock.GetUtcNow());

        var spent = await db.AiUsageLedger
            .Where(entry => entry.CreatedAt >= start
                && entry.CreatedAt < end
                && entry.TaskAlias != ReservationTaskAlias)
            .SumAsync(entry => entry.EstimatedCostPhp, ct);

        var reserved = await (
            from entry in db.AiUsageLedger
            join interview in db.Interviews on entry.Id equals interview.ReservationLedgerEntryId
            where entry.ReservationStatus == "reserved"
            select entry.EstimatedCostPhp).SumAsync(ct);

        return new BudgetStatus(
            cap,
            spent,
            reserved,
            Math.Max(0m, cap - spent - reserved),
            spent + reserved >= 0.8m * cap);
    }

    public decimal ReservationCost(int durationMinutes, string channel)
    {
        var voice = channel == InterviewChannels.Voice;
        var (usdPerMinute, _) = rateCard.Estimate(
            voice ? gemini.LiveModelId : gemini.ReasoningModelId,
            voice ? options.LiveInputTokensPerMinute : options.InputTokensPerMinute,
            voice ? options.LiveOutputTokensPerMinute : options.OutputTokensPerMinute,
            0);

        var php = decimal.Round(durationMinutes * usdPerMinute * options.FxPhpPerUsd, 2, MidpointRounding.AwayFromZero);
        return Math.Max(0.01m, php);
    }

    public async Task<bool> FitsAsync(decimal reservationPhp, CancellationToken ct)
    {
        var status = await GetStatusAsync(ct);
        return status.SpentPhp + status.ReservedPhp + reservationPhp <= status.CapPhp;
    }

    public async Task ReserveAsync(Interview interview, int minutes, CancellationToken ct)
    {
        var php = ReservationCost(minutes, interview.Channel);
        var modelId = interview.Channel == InterviewChannels.Voice ? gemini.LiveModelId : gemini.ReasoningModelId;
        var (_, rateCardVersion) = rateCard.Estimate(modelId, 0, 0, 0);
        var reservation = new ReservationWrite(
            interview.ReservationLedgerEntryId ?? Guid.NewGuid(),
            $"interview:{interview.Id}:reservation",
            modelId,
            php,
            options.FxPhpPerUsd > 0 ? php / options.FxPhpPerUsd : 0m,
            options.FxPhpPerUsd,
            rateCardVersion,
            "{}");

        Guid entryId;
        if (interview.ReservationLedgerEntryId is null)
        {
            entryId = await ledger.ReserveAsync(reservation, ct);
            reservation = reservation with { EntryId = entryId };
        }
        else
        {
            await ledger.ReReserveAsync(reservation, ct);
            entryId = interview.ReservationLedgerEntryId.Value;
        }

        interview.ReservationLedgerEntryId = entryId;
        interview.ReservationSpendBaselinePhp = await TurnSpendAsync(interview.Id, ct);
        interview.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    public Task ReleaseAsync(Interview interview, CancellationToken ct) =>
        StampAsync(interview, released: true, ct);

    public Task ReconcileAsync(Interview interview, CancellationToken ct) =>
        StampAsync(interview, released: false, ct);

    public async Task<bool> IsOverReservedAsync(Interview interview, CancellationToken ct)
    {
        if (interview.ReservationLedgerEntryId is not { } entryId)
        {
            return false;
        }

        var reserved = await db.AiUsageLedger
            .AsNoTracking()
            .Where(entry => entry.Id == entryId && entry.ReservationStatus == "reserved")
            .Select(entry => (decimal?)entry.EstimatedCostPhp)
            .FirstOrDefaultAsync(ct);
        if (reserved is not { } amount)
        {
            return false;
        }

        return await TurnSpendAsync(interview.Id, ct) - interview.ReservationSpendBaselinePhp > amount;
    }

    public async Task<bool> HasHeldReservationAsync(Interview interview, CancellationToken ct)
    {
        if (interview.ReservationLedgerEntryId is not { } entryId)
        {
            return false;
        }

        return await db.AiUsageLedger
            .AsNoTracking()
            .AnyAsync(entry => entry.Id == entryId && entry.ReservationStatus == "reserved", ct);
    }

    public async Task<bool> IsProtectedAsync(Guid interviewId, CancellationToken ct)
    {
        // A held reservation or an unfinished report must stay callable, even at the monthly cap (R9).
        var interview = await db.Interviews
            .AsNoTracking()
            .Where(row => row.Id == interviewId)
            .Select(row => new { row.ReservationLedgerEntryId })
            .FirstOrDefaultAsync(ct);
        if (interview is null)
        {
            return false;
        }

        if (interview.ReservationLedgerEntryId is { } entryId
            && await db.AiUsageLedger.AnyAsync(
                entry => entry.Id == entryId && entry.ReservationStatus == "reserved",
                ct))
        {
            return true;
        }

        var latestReport = await db.InterviewReports
            .AsNoTracking()
            .Where(report => report.InterviewId == interviewId)
            .OrderByDescending(report => report.Version)
            .Select(report => report.Status)
            .FirstOrDefaultAsync(ct);

        return latestReport is ReportStatuses.Pending or ReportStatuses.Failed;
    }

    public async Task<decimal> ReservationPhpAsync(Guid interviewId, CancellationToken ct) =>
        await (
            from interview in db.Interviews
            join entry in db.AiUsageLedger on interview.ReservationLedgerEntryId equals entry.Id
            where interview.Id == interviewId && entry.ReservationStatus == "reserved"
            select (decimal?)entry.EstimatedCostPhp).FirstOrDefaultAsync(ct) ?? 0m;

    private async Task StampAsync(Interview interview, bool released, CancellationToken ct)
    {
        if (interview.ReservationLedgerEntryId is not { } entryId)
        {
            return;
        }

        var actual = await TurnSpendAsync(interview.Id, ct);
        if (released)
        {
            await ledger.ReleaseAsync(entryId, actual, ct);
        }
        else
        {
            await ledger.ReconcileAsync(entryId, actual, ct);
        }

        interview.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    private Task<decimal> TurnSpendAsync(Guid interviewId, CancellationToken ct)
    {
        var prefix = $"interview:{interviewId}:";

        return db.AiUsageLedger
            .Where(entry => entry.OperationId.StartsWith(prefix + "turn:")
                || entry.OperationId.StartsWith(prefix + "eval:")
                || entry.OperationId.StartsWith(prefix + "report:")
                || entry.OperationId.StartsWith(prefix + "live:")
                || entry.OperationId.StartsWith(prefix + "hint:"))
            .SumAsync(entry => entry.EstimatedCostPhp, ct);
    }

    private static (DateTimeOffset Start, DateTimeOffset End) ManilaMonth(DateTimeOffset now)
    {
        var manila = now.ToOffset(ManilaOffset);
        var start = new DateTimeOffset(manila.Year, manila.Month, 1, 0, 0, 0, ManilaOffset);
        return (start.ToUniversalTime(), start.AddMonths(1).ToUniversalTime());
    }
}
