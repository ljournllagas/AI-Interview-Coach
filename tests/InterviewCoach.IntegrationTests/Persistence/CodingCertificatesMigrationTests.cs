using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class CodingCertificatesMigrationTests(ApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_table_takes_one_certificate_for_each_track_and_down_drops_it()
    {
        var connectionString = await factory.CreateIsolatedDatabaseAsync();
        await using var db = factory.CreateDbContext(connectionString);
        var migrations = db.Database.GetMigrations().ToList();
        var migration = migrations.Single(name => name.EndsWith("_CodingCertificates", StringComparison.Ordinal));
        var before = migrations[migrations.IndexOf(migration) - 1];
        await db.GetService<IMigrator>().MigrateAsync(before, Ct);
        Assert.False(await TableExistsAsync(db));

        await db.GetService<IMigrator>().MigrateAsync(migration, Ct);

        Assert.True(await TableExistsAsync(db));
        var user = Guid.NewGuid();
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO users (id, created_at, updated_at) VALUES ({user}, now(), now())", Ct);
        await InsertAsync(db, user, "coding_track", "ai-engineer", null, "code-1");
        await AssertRefusedAsync(PostgresErrorCodes.UniqueViolation, () => InsertAsync(db, user, "coding_track", "ai-engineer", null, "code-2"));
        await AssertRefusedAsync(PostgresErrorCodes.UniqueViolation, () => InsertAsync(db, user, "coding_track", "data-engineer", null, "code-1"));
        await AssertRefusedAsync(PostgresErrorCodes.CheckViolation, () => InsertAsync(db, user, "other", "data-engineer", null, "code-2"));
        await AssertRefusedAsync(PostgresErrorCodes.CheckViolation, () => InsertAsync(db, user, "coding_track", "data-engineer", "senior", "code-2"));
        await AssertRefusedAsync(PostgresErrorCodes.CheckViolation, () => InsertAsync(db, user, "practice_interview", "ai-engineer", null, "code-2"));
        await InsertAsync(db, user, "practice_interview", "ai-engineer", "junior", "code-2");
        await InsertAsync(db, user, "practice_interview", "ai-engineer", "senior", "code-3");
        await AssertRefusedAsync(PostgresErrorCodes.UniqueViolation, () => InsertAsync(db, user, "practice_interview", "ai-engineer", "senior", "code-4"));

        await db.Database.ExecuteSqlAsync($"DELETE FROM users WHERE id = {user}", Ct);
        Assert.Equal(0, await db.Database.SqlQuery<int>($"""SELECT count(*)::int AS "Value" FROM certificates""").SingleAsync(Ct));

        await db.GetService<IMigrator>().MigrateAsync(before, Ct);

        Assert.False(await TableExistsAsync(db));
    }

    private static Task<bool> TableExistsAsync(AppDbContext db) =>
        db.Database.SqlQuery<bool>(
            $"""SELECT to_regclass('public.certificates') IS NOT NULL AS "Value" """).SingleAsync(Ct);

    private static Task<int> InsertAsync(AppDbContext db, Guid user, string kind, string profile, string? level, string code) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO certificates (user_id, kind, career_profile_key, target_level, holder_name, code, facts, rules_version, issued_at)
            VALUES ({user}, {kind}, {profile}, {level}, 'Ada', {code}, jsonb_build_object(), 1, now())
            """,
            Ct);

    private static async Task AssertRefusedAsync(string sqlState, Func<Task<int>> insert) =>
        Assert.Equal(sqlState, (await Assert.ThrowsAsync<PostgresException>(insert)).SqlState);
}
