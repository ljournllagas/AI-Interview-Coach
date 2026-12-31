using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class GuidedProjectMigrationTests(ApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_table_takes_one_row_for_each_item_and_down_drops_it()
    {
        var connectionString = await factory.CreateIsolatedDatabaseAsync();
        await using var db = factory.CreateDbContext(connectionString);
        var migrations = db.Database.GetMigrations().ToList();
        var migration = migrations.Single(name => name.EndsWith("_GuidedProject", StringComparison.Ordinal));
        var before = migrations[migrations.IndexOf(migration) - 1];
        await db.GetService<IMigrator>().MigrateAsync(before, Ct);
        Assert.False(await TableExistsAsync(db));

        await db.GetService<IMigrator>().MigrateAsync(migration, Ct);

        Assert.True(await TableExistsAsync(db));
        var user = Guid.NewGuid();
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO users (id, created_at, updated_at) VALUES ({user}, now(), now())", Ct);
        await InsertAsync(db, user, "s1-1", "check", null);
        await InsertAsync(db, user, "q1", "answer", "A note.");
        await AssertRefusedAsync(PostgresErrorCodes.UniqueViolation, () => InsertAsync(db, user, "s1-1", "check", null));
        await AssertRefusedAsync(PostgresErrorCodes.CheckViolation, () => InsertAsync(db, user, "s1-2", "other", null));
        await AssertRefusedAsync(PostgresErrorCodes.CheckViolation, () => InsertAsync(db, user, "s1-2", "check", "text"));
        await AssertRefusedAsync(PostgresErrorCodes.CheckViolation, () => InsertAsync(db, user, "q2", "answer", null));

        await db.GetService<IMigrator>().MigrateAsync(before, Ct);

        Assert.False(await TableExistsAsync(db));
    }

    private static Task<bool> TableExistsAsync(AppDbContext db) =>
        db.Database.SqlQuery<bool>(
            $"""SELECT to_regclass('public.project_progress_items') IS NOT NULL AS "Value" """).SingleAsync(Ct);

    private static Task<int> InsertAsync(AppDbContext db, Guid user, string item, string kind, string? answer) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO project_progress_items (user_id, project_key, item_id, kind, answer_text, created_at, updated_at)
            VALUES ({user}, 'dotnet-loan-desk', {item}, {kind}, {answer}, now(), now())
            """,
            Ct);

    private static async Task AssertRefusedAsync(string sqlState, Func<Task<int>> insert) =>
        Assert.Equal(sqlState, (await Assert.ThrowsAsync<PostgresException>(insert)).SqlState);
}
