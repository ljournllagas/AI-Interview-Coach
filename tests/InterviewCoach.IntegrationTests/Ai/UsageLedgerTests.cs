using InterviewCoach.Application.Ai;
using InterviewCoach.Domain.Ai;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace InterviewCoach.IntegrationTests.Ai;

[Collection("api")]
public sealed class UsageLedgerTests(ApiFactory factory)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Duplicate_operation_id_creates_one_row()
    {
        var record = Record();

        await using (var db = factory.CreateDbContext())
        {
            var ledger = Ledger(db);
            await ledger.RecordAsync(record, Ct);
            await ledger.RecordAsync(record, Ct);
        }

        var row = await SingleRow(record.OperationId);
        Assert.Equal("reconciled", row.ReservationStatus);
        Assert.Equal(TaskAliases.TextEconomy, row.TaskAlias);
        Assert.Equal(record.ModelId, row.ModelId);
        Assert.Equal(1_000_000, row.InputTokens);
        Assert.Equal(1_000_000, row.OutputTokens);
        Assert.Equal(1_000_000, row.ThinkingTokens);
        Assert.Equal(5m, row.EstimatedCostUsd);
        Assert.Equal("card-1", row.RateCardVersion);
        Assert.Equal(56.5m, row.FxPhpPerUsd);
        Assert.Equal(282.5m, row.EstimatedCostPhp);
        Assert.NotNull(row.ReconciledAt);
    }

    [Fact]
    public async Task Concurrent_same_operation_id_one_row_no_exception()
    {
        var record = Record();

        await using var first = factory.CreateDbContext();
        await using var second = factory.CreateDbContext();

        await Task.WhenAll(
            Ledger(first).RecordAsync(record, Ct),
            Ledger(second).RecordAsync(record, Ct));

        await SingleRow(record.OperationId);
    }

    private static UsageRecord Record() => new(
        $"usage-{Guid.NewGuid():N}",
        TaskAliases.TextEconomy,
        "test-model",
        1_000_000,
        1_000_000,
        1_000_000,
        """{"promptTokenCount":1000000,"candidatesTokenCount":1000000,"thoughtsTokenCount":1000000}""");

    private static UsageLedger Ledger(AppDbContext db) => new(
        db,
        new RateCard(
            new Dictionary<string, RateCardEntry>
            {
                ["test-model"] = new() { InputPerMillionUsd = 1m, OutputPerMillionUsd = 2m },
            },
            "card-1"),
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["AiBudget:FxPhpPerUsd"] = "56.5" })
            .Build(),
        TimeProvider.System);

    private async Task<AiUsageLedgerEntry> SingleRow(string operationId)
    {
        await using var db = factory.CreateDbContext();
        var rows = await db.AiUsageLedger
            .Where(entry => entry.OperationId == operationId)
            .ToListAsync(Ct);
        return Assert.Single(rows);
    }
}
