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
        Assert.Null(read.Feedback);
        Assert.Null(read.FeedbackPromptVersion);
        Assert.Null(read.FeedbackModelId);
        Assert.Null(read.FeedbackAt);

        attempt.Feedback = """{"summary":"Coach","rootCause":"Cause","suggestions":["S"],"nextSteps":["N"]}""";
        attempt.FeedbackPromptVersion = "coding-review-1";
        attempt.FeedbackModelId = "test-reasoning";
        attempt.FeedbackAt = new DateTimeOffset(2026, 12, 17, 1, 0, 0, TimeSpan.Zero);
        await db.SaveChangesAsync(Ct);
        await using (var feedbackDb = factory.CreateDbContext())
        {
            var withFeedback = await feedbackDb.CodingAttempts.AsNoTracking().SingleAsync(row => row.Id == attempt.Id, Ct);
            using var feedbackJson = System.Text.Json.JsonDocument.Parse(withFeedback.Feedback!);
            Assert.Equal("Coach", feedbackJson.RootElement.GetProperty("summary").GetString());
            Assert.Equal("coding-review-1", withFeedback.FeedbackPromptVersion);
            Assert.Equal("test-reasoning", withFeedback.FeedbackModelId);
            Assert.Equal(attempt.FeedbackAt, withFeedback.FeedbackAt);
        }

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

        await using var third = factory.CreateDbContext();
        third.CodingAttempts.Add(new CodingAttempt
        {
            Id = Guid.NewGuid(),
            ChallengeKey = "x",
            Language = "python",
            CareerProfileKey = "ai-engineer",
            Code = "code",
            Status = "unknown_status",
            PassedTests = 0,
            TotalTests = 1,
            Result = "{}",
            CreatedAt = DateTimeOffset.UtcNow,
        });
        var statusError = await Assert.ThrowsAsync<DbUpdateException>(() => third.SaveChangesAsync(Ct));
        Assert.Equal("23514", Assert.IsType<PostgresException>(statusError.InnerException).SqlState);

        await using var fourth = factory.CreateDbContext();
        fourth.CodingAttempts.Add(new CodingAttempt
        {
            Id = Guid.NewGuid(),
            ChallengeKey = "x",
            Language = "python",
            CareerProfileKey = "ai-engineer",
            Code = "code",
            Status = "passed",
            PassedTests = 5,
            TotalTests = 4,
            Result = "{}",
            CreatedAt = DateTimeOffset.UtcNow,
        });
        var countError = await Assert.ThrowsAsync<DbUpdateException>(() => fourth.SaveChangesAsync(Ct));
        Assert.Equal("23514", Assert.IsType<PostgresException>(countError.InnerException).SqlState);

        var indexes = await factory.CreateDbContext().Database
            .SqlQuery<string>($"SELECT indexname FROM pg_indexes WHERE tablename = 'coding_attempts'")
            .ToListAsync(Ct);
        Assert.Contains("ix_coding_attempts_profile_created_at", indexes);
        Assert.Contains("ix_coding_attempts_challenge_profile_created_at", indexes);
    }
}
