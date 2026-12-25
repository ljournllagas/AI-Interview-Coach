using InterviewCoach.Domain.Coding;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class CodingAttemptRatingMigrationTests(ApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rating_columns_are_checked_and_the_migration_goes_down_and_up_without_losing_attempts()
    {
        var connectionString = await factory.CreateIsolatedDatabaseAsync();
        string migration;
        string previous;
        await using (var db = factory.CreateDbContext(connectionString))
        {
            var migrations = db.Database.GetMigrations().ToList();
            migration = migrations.Single(name => name.EndsWith("_AddCodingAttemptRating", StringComparison.Ordinal));
            previous = migrations[migrations.IndexOf(migration) - 1];
        }

        var id = Guid.NewGuid();
        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId, connectionString))
        {
            db.CodingAttempts.Add(new CodingAttempt
            {
                Id = id,
                ChallengeKey = "distinct-in-order",
                Language = "csharp",
                CareerProfileKey = "dotnet-backend-engineer",
                Code = "code",
                Status = "passed",
                PassedTests = 5,
                TotalTests = 5,
                Result = "{}",
                CreatedAt = new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero),
            });
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = factory.CreateDbContext(connectionString))
        {
            foreach (var invalid in new[]
                     {
                         "UPDATE coding_attempts SET rating = 'solid', rated_at = now()",
                         "UPDATE coding_attempts SET rating = 'got-it'",
                         "UPDATE coding_attempts SET rated_at = now()",
                     })
            {
                var exception = await Assert.ThrowsAsync<PostgresException>(() =>
                    db.Database.ExecuteSqlRawAsync(invalid, Ct));
                Assert.Equal("23514", exception.SqlState);
            }

            await db.Database.ExecuteSqlAsync(
                $"UPDATE coding_attempts SET rating = 'needs-practice', rated_at = now()", Ct);

            await db.GetService<IMigrator>().MigrateAsync(previous, Ct);
            Assert.Empty(await RatingColumnsAsync(db));
            Assert.Equal(1, await db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM coding_attempts").SingleAsync(Ct));

            await db.GetService<IMigrator>().MigrateAsync(migration, Ct);
            Assert.Equal(["rated_at:YES", "rating:YES"], await RatingColumnsAsync(db));
        }
    }

    private static async Task<List<string>> RatingColumnsAsync(AppDbContext db) =>
        (await db.Database.SqlQuery<string>($"""
            SELECT column_name || ':' || is_nullable AS "Value"
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'coding_attempts' AND column_name IN ('rating', 'rated_at')
            """).ToListAsync(Ct)).Order(StringComparer.Ordinal).ToList();
}
