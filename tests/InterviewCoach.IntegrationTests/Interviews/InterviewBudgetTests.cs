using InterviewCoach.Domain.Ai;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Interviews;

[Collection("api-interviews")]
public sealed class InterviewBudgetTests(ApiFactory factory) : InterviewTestBase(factory)
{
    [Fact]
    public async Task Reservation_cost_uses_the_rate_card_and_fx()
    {
        await using var db = Factory.CreateDbContext();
        var budget = Budget(db);

        Assert.Equal(1.25m, budget.ReservationCost(30, "text"));
        Assert.Equal(0.63m, budget.ReservationCost(15, "text"));
        Assert.Equal(5.02m, budget.ReservationCost(120, "text"));
        Assert.Equal(22.88m, budget.ReservationCost(30, "voice"));
    }

    [Fact]
    public async Task Live_spend_counts_toward_over_reservation_and_reconciled_actual()
    {
        await using var db = Factory.CreateDbContext();
        var interview = await SeedInterviewAsync(db);
        var budget = Budget(db);
        await budget.ReserveAsync(interview, 30, Ct);

        Assert.False(await budget.IsOverReservedAsync(interview, Ct));

        await InsertLedgerRowAsync(
            db, Guid.NewGuid(), $"interview:{interview.Id}:live:usage-1", 999m, DateTimeOffset.UtcNow, taskAlias: "gemini.live.voice");

        Assert.True(await budget.IsOverReservedAsync(interview, Ct));

        await budget.ReconcileAsync(interview, Ct);
        var row = await ReadRowAsync($"interview:{interview.Id}:reservation");
        Assert.Equal(999m, row.ActualCostPhp);
    }

    [Fact]
    public async Task Month_boundary_uses_manila_dates()
    {
        await using var db = Factory.CreateDbContext();
        var start = ManilaMonthStart();
        await InsertLedgerRowAsync(db, Guid.NewGuid(), "previous-month", 50m, start.AddSeconds(-1));
        await InsertLedgerRowAsync(db, Guid.NewGuid(), "current-month", 100m, start);

        var status = await Budget(db).GetStatusAsync(Ct);

        Assert.Equal(100m, status.SpentPhp);
    }

    [Fact]
    public async Task Remaining_is_clamped_at_zero()
    {
        await using var db = Factory.CreateDbContext();
        await InsertLedgerRowAsync(db, Guid.NewGuid(), "over-budget", 1200m, DateTimeOffset.UtcNow);

        var status = await Budget(db).GetStatusAsync(Ct);

        Assert.Equal(1200m, status.SpentPhp);
        Assert.Equal(0m, status.RemainingPhp);
        Assert.True(status.Warning);
    }

    [Theory]
    [InlineData(800, true)]
    [InlineData(799, false)]
    public async Task Warning_starts_at_eighty_percent(int spend, bool warning)
    {
        await using var db = Factory.CreateDbContext();
        await InsertLedgerRowAsync(db, Guid.NewGuid(), "warning", spend, DateTimeOffset.UtcNow);

        var status = await Budget(db).GetStatusAsync(Ct);

        Assert.Equal(warning, status.Warning);
    }

    [Fact]
    public async Task Reserved_row_from_last_month_still_counts()
    {
        await using var db = Factory.CreateDbContext();
        var entryId = Guid.NewGuid();
        await InsertLedgerRowAsync(
            db,
            entryId,
            "interview:cross-month:reservation",
            0.81m,
            ManilaMonthStart().AddMonths(-1),
            "reserved",
            "interview.reservation");
        await SeedInterviewAsync(db, reservationEntryId: entryId);

        var status = await Budget(db).GetStatusAsync(Ct);

        Assert.Equal(0.81m, status.ReservedPhp);
        Assert.Equal(0m, status.SpentPhp);
    }

    [Fact]
    public async Task Reservation_writes_the_full_row_and_is_reused_across_pause_and_resume()
    {
        await using var db = Factory.CreateDbContext();
        var interview = await SeedInterviewAsync(db);
        var budget = Budget(db);
        var operationId = $"interview:{interview.Id}:reservation";

        await budget.ReserveAsync(interview, 30, Ct);

        Assert.NotNull(interview.ReservationLedgerEntryId);
        var row = await ReadRowAsync(operationId);
        Assert.Equal("interview.reservation", row.TaskAlias);
        Assert.Equal("test-reasoning", row.ModelId);
        Assert.Equal(0, row.InputTokens);
        Assert.Equal(0, row.OutputTokens);
        Assert.Equal(1.25m, row.EstimatedCostPhp);
        Assert.Equal(1.25m / 56.5m, row.EstimatedCostUsd, 7);
        Assert.Equal(56.5m, row.FxPhpPerUsd);
        Assert.Equal("test-card", row.RateCardVersion);
        Assert.Equal("reserved", row.ReservationStatus);
        Assert.Null(row.ReconciledAt);
        Assert.Equal(1.25m, await budget.ReservationPhpAsync(interview.Id, Ct));

        await budget.ReleaseAsync(interview, Ct);

        row = await ReadRowAsync(operationId);
        Assert.Equal("released", row.ReservationStatus);
        Assert.Equal(0m, row.ActualCostPhp);
        Assert.NotNull(row.ReconciledAt);
        Assert.Equal(0m, await budget.ReservationPhpAsync(interview.Id, Ct));

        interview.ActiveSeconds = 900;
        await db.SaveChangesAsync(Ct);
        await budget.ReserveAsync(interview, 15, Ct);

        row = await ReadRowAsync(operationId);
        Assert.Equal("reserved", row.ReservationStatus);
        Assert.Null(row.ReconciledAt);
        Assert.Equal(0.63m, row.EstimatedCostPhp);
        Assert.Equal(0.63m / 56.5m, row.EstimatedCostUsd, 7);
        Assert.Equal(
            1,
            await Factory.CreateDbContext().AiUsageLedger.CountAsync(e => e.OperationId == operationId, Ct));

        await budget.ReconcileAsync(interview, Ct);

        row = await ReadRowAsync(operationId);
        Assert.Equal("reconciled", row.ReservationStatus);
        Assert.NotNull(row.ReconciledAt);
    }

    [Fact]
    public async Task Reserve_sets_the_spend_baseline_and_release_stamps_turn_spend()
    {
        await using var db = Factory.CreateDbContext();
        var interview = await SeedInterviewAsync(db);
        await InsertLedgerRowAsync(
            db,
            Guid.NewGuid(),
            $"interview:{interview.Id}:turn:1:gen:abcdef01",
            5m,
            DateTimeOffset.UtcNow);
        var budget = Budget(db);

        await budget.ReserveAsync(interview, 30, Ct);

        Assert.Equal(5m, interview.ReservationSpendBaselinePhp);

        await budget.ReleaseAsync(interview, Ct);

        var row = await ReadRowAsync($"interview:{interview.Id}:reservation");
        Assert.Equal("released", row.ReservationStatus);
        Assert.Equal(5m, row.ActualCostPhp);
    }

    [Fact]
    public async Task Protected_when_reserved_even_paused()
    {
        await using var db = Factory.CreateDbContext();
        var entryId = Guid.NewGuid();
        await InsertLedgerRowAsync(
            db,
            entryId,
            "interview:protected:reservation",
            0.81m,
            DateTimeOffset.UtcNow,
            "reserved",
            "interview.reservation");
        var paused = await SeedInterviewAsync(db, InterviewStatuses.Paused, entryId);

        Assert.True(await Budget(db).IsProtectedAsync(paused.Id, Ct));
    }

    [Fact]
    public async Task Protected_when_latest_report_failed()
    {
        await using var db = Factory.CreateDbContext();
        var interview = await SeedInterviewAsync(db, InterviewStatuses.Ended);
        AddReport(db, interview.Id, version: 1, ReportStatuses.Failed);
        await db.SaveChangesAsync(Ct);
        var budget = Budget(db);

        Assert.True(await budget.IsProtectedAsync(interview.Id, Ct));

        AddReport(db, interview.Id, version: 2, ReportStatuses.Completed);
        await db.SaveChangesAsync(Ct);

        Assert.False(await budget.IsProtectedAsync(interview.Id, Ct));
    }

    [Fact]
    public async Task Not_protected_when_reconciled_without_report()
    {
        await using var db = Factory.CreateDbContext();
        var entryId = Guid.NewGuid();
        await InsertLedgerRowAsync(
            db,
            entryId,
            "interview:reconciled:reservation",
            0.81m,
            DateTimeOffset.UtcNow,
            "reconciled",
            "interview.reservation");
        var ended = await SeedInterviewAsync(db, InterviewStatuses.Ended, entryId);

        Assert.False(await Budget(db).IsProtectedAsync(ended.Id, Ct));
    }

    [Fact]
    public async Task Spend_includes_turn_eval_and_report_rows()
    {
        await using var db = Factory.CreateDbContext();
        var interview = await SeedInterviewAsync(db);
        var other = Guid.NewGuid();
        await InsertLedgerRowAsync(
            db, Guid.NewGuid(), $"interview:{interview.Id}:turn:1:gen:abcdef01", 1m, DateTimeOffset.UtcNow);
        await InsertLedgerRowAsync(
            db, Guid.NewGuid(), $"interview:{interview.Id}:eval:{Guid.NewGuid()}:gen:abcdef02", 2m, DateTimeOffset.UtcNow);
        await InsertLedgerRowAsync(
            db, Guid.NewGuid(), $"interview:{interview.Id}:report:1:gen:abcdef03", 3m, DateTimeOffset.UtcNow);
        await InsertLedgerRowAsync(
            db, Guid.NewGuid(), $"interview:{other}:turn:1:gen:abcdef04", 9m, DateTimeOffset.UtcNow);
        var budget = Budget(db);

        await budget.ReserveAsync(interview, 30, Ct);
        await budget.ReleaseAsync(interview, Ct);

        var row = await ReadRowAsync($"interview:{interview.Id}:reservation");
        Assert.Equal(6m, row.ActualCostPhp);
    }

    private static void AddReport(AppDbContext db, Guid interviewId, int version, string status)
    {
        var now = DateTimeOffset.UtcNow;
        db.InterviewReports.Add(new InterviewReport
        {
            Id = Guid.NewGuid(),
            InterviewId = interviewId,
            Version = version,
            Status = status,
            ModelId = "test-reasoning",
            PromptVersion = "report-1",
            CreatedAt = now,
            UpdatedAt = now,
        });
    }

    private async Task<AiUsageLedgerEntry> ReadRowAsync(string operationId)
    {
        await using var db = Factory.CreateDbContext();
        return await db.AiUsageLedger.AsNoTracking()
            .SingleAsync(entry => entry.OperationId == operationId, Ct);
    }
}
