using InterviewCoach.Application.Ai;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Ai;
using InterviewCoach.IntegrationTests.Infrastructure;

namespace InterviewCoach.IntegrationTests.Interviews;

[Collection("api-interviews")]
public sealed class AiBudgetGuardTests(ApiFactory factory) : InterviewTestBase(factory)
{
    [Fact]
    public async Task Reserved_interview_passes_even_when_spend_is_at_the_cap()
    {
        await using var db = Factory.CreateDbContext();
        var entryId = Guid.NewGuid();
        await InsertLedgerRowAsync(
            db, entryId, "interview:reserved:reservation", 0.81m, DateTimeOffset.UtcNow,
            "reserved", "interview.reservation");
        var interview = await SeedInterviewAsync(db, InterviewStatuses.Ready, entryId);
        await InsertLedgerRowAsync(db, Guid.NewGuid(), "spend", 1200m, DateTimeOffset.UtcNow);

        var guard = new AiBudgetGuard(Budget(db));

        await guard.EnsureCanSpendAsync(interview.Id, Ct);
    }

    [Fact]
    public async Task Null_interview_is_refused_at_the_cap()
    {
        await using var db = Factory.CreateDbContext();
        await InsertLedgerRowAsync(db, Guid.NewGuid(), "spend", 1000m, DateTimeOffset.UtcNow);

        var guard = new AiBudgetGuard(Budget(db));

        var exception = await Assert.ThrowsAsync<AiBudgetLimitReachedException>(
            () => guard.EnsureCanSpendAsync(null, Ct));
        Assert.Equal("The monthly AI budget is used up. Try again next month.", exception.Message);
    }

    [Fact]
    public async Task Released_reservation_is_refused_at_the_cap()
    {
        await using var db = Factory.CreateDbContext();
        var entryId = Guid.NewGuid();
        await InsertLedgerRowAsync(
            db, entryId, "interview:released:reservation", 0.81m, DateTimeOffset.UtcNow,
            "released", "interview.reservation");
        var interview = await SeedInterviewAsync(db, InterviewStatuses.Ready, entryId);
        await InsertLedgerRowAsync(db, Guid.NewGuid(), "spend", 1000m, DateTimeOffset.UtcNow);

        var guard = new AiBudgetGuard(Budget(db));

        await Assert.ThrowsAsync<AiBudgetLimitReachedException>(
            () => guard.EnsureCanSpendAsync(interview.Id, Ct));
    }
}
