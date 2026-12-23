using InterviewCoach.Domain.Progress;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class WeakEvidenceReviewSourceMigrationTests(ApiFactory factory) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM review_completions;", Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM review_completions;", Ct);
    }

    [Fact]
    public async Task Source_check_allows_weak_evidence_sources()
    {
        await using (var db = factory.CreateDbContext())
        {
            var checks = await db.Database.SqlQuery<string>($"""
                SELECT pg_get_constraintdef(oid)
                FROM pg_constraint
                WHERE conname = 'ck_review_completions_source'
                """).ToListAsync(Ct);
            var check = Assert.Single(checks);
            foreach (var source in new[]
                     {
                         "learning_plan",
                         "quiz_miss",
                         "drill",
                         "prep_bank",
                         "glossary",
                         "explain_back",
                         "coding_attempt",
                         "practice_drill",
                     })
            {
                Assert.Contains($"'{source}'", check, StringComparison.Ordinal);
            }
        }

        var now = new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);
        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            db.ReviewCompletions.AddRange(
                new ReviewCompletion
                {
                    Id = Guid.NewGuid(),
                    Source = "coding_attempt",
                    ItemKey = "dotnet:distinct-in-order",
                    CompletedAt = now,
                    NextReviewAt = now.AddDays(2),
                },
                new ReviewCompletion
                {
                    Id = Guid.NewGuid(),
                    Source = "practice_drill",
                    ItemKey = Guid.NewGuid().ToString("D").ToLowerInvariant(),
                    CompletedAt = now,
                    NextReviewAt = now.AddDays(2),
                });
            await db.SaveChangesAsync(Ct);
            Assert.Equal(2, await db.ReviewCompletions.CountAsync(Ct));
        }

        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            db.ReviewCompletions.Add(new ReviewCompletion
            {
                Id = Guid.NewGuid(),
                Source = "answer_coach",
                ItemKey = "a:b",
                CompletedAt = now,
                NextReviewAt = now.AddDays(2),
            });
            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
            Assert.Equal("23514", Assert.IsType<PostgresException>(exception.InnerException).SqlState);
        }
    }

    [Fact]
    public async Task Down_migration_removes_weak_evidence_completions_and_restores_six_value_check()
    {
        const string previousMigration = "20261223063253_AddStudyExplainBackAttempts";
        var connectionString = await factory.CreateIsolatedDatabaseAsync();
        string latestMigration;
        await using (var db = factory.CreateDbContext(connectionString))
        {
            var migrations = db.Database.GetMigrations().ToList();
            var weakEvidenceMigration = migrations.Single(migration =>
                migration.EndsWith("_AddWeakEvidenceReviewSources", StringComparison.Ordinal));
            latestMigration = migrations[^1];
            Assert.Equal(weakEvidenceMigration, latestMigration);
            Assert.Equal(previousMigration, migrations[^2]);
        }

        var now = new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);
        var codingCompletionId = Guid.NewGuid();
        var practiceCompletionId = Guid.NewGuid();
        var sixSourceIds = new Dictionary<string, Guid>(StringComparer.Ordinal)
        {
            ["learning_plan"] = Guid.NewGuid(),
            ["quiz_miss"] = Guid.NewGuid(),
            ["drill"] = Guid.NewGuid(),
            ["prep_bank"] = Guid.NewGuid(),
            ["glossary"] = Guid.NewGuid(),
            ["explain_back"] = Guid.NewGuid(),
        };
        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId, connectionString))
        {
            db.ReviewCompletions.AddRange(
                new ReviewCompletion
                {
                    Id = codingCompletionId,
                    Source = "coding_attempt",
                    ItemKey = "dotnet:distinct-in-order",
                    CompletedAt = now,
                    NextReviewAt = now.AddDays(2),
                },
                new ReviewCompletion
                {
                    Id = practiceCompletionId,
                    Source = "practice_drill",
                    ItemKey = Guid.NewGuid().ToString("D").ToLowerInvariant(),
                    CompletedAt = now,
                    NextReviewAt = now.AddDays(2),
                });
            foreach (var (source, id) in sixSourceIds)
            {
                db.ReviewCompletions.Add(new ReviewCompletion
                {
                    Id = id,
                    Source = source,
                    ItemKey = $"{source}-key",
                    CompletedAt = now,
                    NextReviewAt = now.AddDays(2),
                });
            }

            await db.SaveChangesAsync(Ct);
        }

        try
        {
            await using (var db = factory.CreateDbContext(connectionString))
            {
                var migrator = db.GetService<IMigrator>();
                await migrator.MigrateAsync(previousMigration, Ct);
            }

            await using (var db = factory.CreateDbContext(connectionString))
            {
                var remainingIds = await db.Database
                    .SqlQuery<Guid>($"SELECT id FROM review_completions")
                    .ToListAsync(Ct);
                Assert.DoesNotContain(codingCompletionId, remainingIds);
                Assert.DoesNotContain(practiceCompletionId, remainingIds);
                foreach (var id in sixSourceIds.Values)
                {
                    Assert.Contains(id, remainingIds);
                }

                var checks = await db.Database
                    .SqlQuery<string>(
                        $"SELECT pg_get_constraintdef(oid) FROM pg_constraint WHERE conname = 'ck_review_completions_source'")
                    .ToListAsync(Ct);
                var check = Assert.Single(checks);
                Assert.DoesNotContain("'coding_attempt'", check, StringComparison.Ordinal);
                Assert.DoesNotContain("'practice_drill'", check, StringComparison.Ordinal);
                Assert.Contains("'explain_back'", check, StringComparison.Ordinal);
            }

            await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId, connectionString))
            {
                db.ReviewCompletions.Add(new ReviewCompletion
                {
                    Id = Guid.NewGuid(),
                    Source = "coding_attempt",
                    ItemKey = "dotnet:distinct-in-order",
                    CompletedAt = now,
                    NextReviewAt = now.AddDays(2),
                });
                var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
                Assert.Equal("23514", Assert.IsType<PostgresException>(exception.InnerException).SqlState);
            }
        }
        finally
        {
            await using (var db = factory.CreateDbContext(connectionString))
            {
                var migrator = db.GetService<IMigrator>();
                await migrator.MigrateAsync(latestMigration, Ct);
            }

            await using (var db = factory.CreateDbContext(connectionString))
            {
                await db.Database.ExecuteSqlAsync($"DELETE FROM review_completions;", Ct);
            }
        }
    }
}
