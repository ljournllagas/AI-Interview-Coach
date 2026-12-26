using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class JobInterviewMigrationTests(ApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_migration_creates_the_table_and_goes_down_and_up()
    {
        var connectionString = await factory.CreateIsolatedDatabaseAsync();
        await using var db = factory.CreateDbContext(connectionString);
        var migrations = db.Database.GetMigrations().ToList();
        var migration = migrations.Single(name => name.EndsWith("_AddJobInterviews", StringComparison.Ordinal));
        var previous = migrations[migrations.IndexOf(migration) - 1];
        Assert.True(await TableExistsAsync(db));

        await db.GetService<IMigrator>().MigrateAsync(previous, Ct);
        Assert.False(await TableExistsAsync(db));

        await db.GetService<IMigrator>().MigrateAsync(migration, Ct);
        Assert.True(await TableExistsAsync(db));
    }

    private static Task<bool> TableExistsAsync(AppDbContext db) =>
        db.Database.SqlQuery<bool>($"SELECT to_regclass('public.job_interviews') IS NOT NULL AS \"Value\"")
            .SingleAsync(Ct);
}
