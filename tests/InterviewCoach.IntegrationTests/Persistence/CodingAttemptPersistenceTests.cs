using InterviewCoach.Domain.Coding;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class CodingAttemptPersistenceTests(ApiFactory factory) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM coding_attempts;", Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Schema_round_trips_attempt_and_enforces_checks()
    {
        await using var db = factory.CreateDbContext();
        var attempt = new CodingAttempt
        {
            Id = Guid.NewGuid(),
            ChallengeKey = "top-k-tokens",
            Language = "python",
            CareerProfileKey = "ai-engineer",
            Code = "code",
            Status = "passed",
            PassedTests = 4,
            TotalTests = 4,
            Result = """{"status":"passed","passedTests":4,"totalTests":4,"tests":[],"compileError":null,"runtimeError":null,"timedOut":false}""",
            CreatedAt = new DateTimeOffset(2026, 12, 17, 0, 0, 0, TimeSpan.Zero),
        };
        db.CodingAttempts.Add(attempt);
        await db.SaveChangesAsync(Ct);
        var read = await db.CodingAttempts.AsNoTracking().SingleAsync(row => row.Id == attempt.Id, Ct);
        Assert.Equal("passed", read.Status);

        await using var second = factory.CreateDbContext();
        second.CodingAttempts.Add(new CodingAttempt
        {
            Id = Guid.NewGuid(),
            ChallengeKey = "x",
            Language = "ruby",
            CareerProfileKey = "ai-engineer",
            Code = "code",
            Status = "passed",
            PassedTests = 0,
            TotalTests = 1,
            Result = "{}",
            CreatedAt = DateTimeOffset.UtcNow,
        });
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => second.SaveChangesAsync(Ct));
        Assert.Equal("23514", Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }
}
