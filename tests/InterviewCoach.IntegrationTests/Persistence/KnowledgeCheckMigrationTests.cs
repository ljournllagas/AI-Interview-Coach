using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class KnowledgeCheckMigrationTests(ApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_migration_allows_one_open_attempt_and_down_removes_what_it_added()
    {
        var connectionString = await factory.CreateIsolatedDatabaseAsync();
        await using var db = factory.CreateDbContext(connectionString);
        var migrations = db.Database.GetMigrations().ToList();
        var migration = migrations.Single(name => name.EndsWith("_KnowledgeCheckAttempts", StringComparison.Ordinal));
        var before = migrations[migrations.IndexOf(migration) - 1];
        Assert.EndsWith("_CodingCertificates", before, StringComparison.Ordinal);
        await db.GetService<IMigrator>().MigrateAsync(before, Ct);
        Assert.False(await TableExistsAsync(db));

        await db.GetService<IMigrator>().MigrateAsync(migration, Ct);

        Assert.True(await TableExistsAsync(db));
        var user = Guid.NewGuid();
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO users (id, created_at, updated_at) VALUES ({user}, now(), now())", Ct);
        await InsertCertificateAsync(db, user, "coding_track", "code-1");
        await InsertCertificateAsync(db, user, "knowledge_check", "code-2");
        await InsertAttemptAsync(db, user);
        var refused = await Assert.ThrowsAsync<PostgresException>(() => InsertAttemptAsync(db, user));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, refused.SqlState);
        // One open attempt for each learner and profile, not for each of the two alone.
        await InsertAttemptAsync(db, user, "data-engineer");
        var other = Guid.NewGuid();
        await db.Database.ExecuteSqlAsync(
            $"INSERT INTO users (id, created_at, updated_at) VALUES ({other}, now(), now())", Ct);
        await InsertAttemptAsync(db, other);
        await db.Database.ExecuteSqlAsync($"UPDATE knowledge_check_attempts SET submitted_at = now()", Ct);
        await InsertAttemptAsync(db, user);

        await db.GetService<IMigrator>().MigrateAsync(before, Ct);

        Assert.False(await TableExistsAsync(db));
        Assert.Equal(
            ["coding_track"],
            await db.Database.SqlQuery<string>($"""SELECT kind AS "Value" FROM certificates""").ToListAsync(Ct));
        var old = await Assert.ThrowsAsync<PostgresException>(
            () => InsertCertificateAsync(db, user, "knowledge_check", "code-3"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, old.SqlState);
    }

    private static Task<bool> TableExistsAsync(AppDbContext db) =>
        db.Database.SqlQuery<bool>(
            $"""SELECT to_regclass('public.knowledge_check_attempts') IS NOT NULL AS "Value" """).SingleAsync(Ct);

    private static Task<int> InsertCertificateAsync(AppDbContext db, Guid user, string kind, string code) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO certificates (user_id, kind, career_profile_key, holder_name, code, facts, rules_version, issued_at)
            VALUES ({user}, {kind}, 'ai-engineer', 'Ada', {code}, jsonb_build_object(), 1, now())
            """,
            Ct);

    private static Task<int> InsertAttemptAsync(AppDbContext db, Guid user, string profile = "ai-engineer") =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO knowledge_check_attempts (user_id, career_profile_key, questions, answers, started_at)
            VALUES ({user}, {profile}, jsonb_build_object(), jsonb_build_object(), now())
            """,
            Ct);
}
