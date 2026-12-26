using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class ScoreCheckMigrationTests(ApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_migration_goes_down_and_up()
    {
        var connectionString = await factory.CreateIsolatedDatabaseAsync();
        await using var db = factory.CreateDbContext(connectionString);
        var migrations = db.Database.GetMigrations().ToList();
        var migration = migrations.Single(name =>
            name.EndsWith("_AddScoreChecksAndContentReports", StringComparison.Ordinal));
        var previous = migrations[migrations.IndexOf(migration) - 1];
        Assert.Equal(["content_reports", "score_checks"], await TablesAsync(db));

        await db.GetService<IMigrator>().MigrateAsync(previous, Ct);
        Assert.Empty(await TablesAsync(db));

        await db.GetService<IMigrator>().MigrateAsync(migration, Ct);
        Assert.Equal(["content_reports", "score_checks"], await TablesAsync(db));
    }

    private static async Task<List<string>> TablesAsync(AppDbContext db) =>
        (await db.Database.SqlQuery<string>($"""
            SELECT table_name AS "Value"
            FROM information_schema.tables
            WHERE table_schema = 'public' AND table_name IN ('score_checks', 'content_reports')
            """).ToListAsync(Ct)).Order(StringComparer.Ordinal).ToList();
}
