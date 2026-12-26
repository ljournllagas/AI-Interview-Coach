using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class DesignRoundMigrationTests(ApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_migration_goes_down_and_up_and_existing_rows_read_standard()
    {
        var connectionString = await factory.CreateIsolatedDatabaseAsync();
        await using var db = factory.CreateDbContext(connectionString);
        await SeedInterviewAsync(db);
        var migrations = db.Database.GetMigrations().ToList();
        var migration = migrations.Single(name => name.EndsWith("_AddDesignRound", StringComparison.Ordinal));
        var previous = migrations[migrations.IndexOf(migration) - 1];
        Assert.Equal(3, await NewColumnCountAsync(db));

        await db.GetService<IMigrator>().MigrateAsync(previous, Ct);
        Assert.Equal(0, await NewColumnCountAsync(db));

        await db.GetService<IMigrator>().MigrateAsync(migration, Ct);
        Assert.Equal(3, await NewColumnCountAsync(db));
        Assert.Equal(
            ["standard"],
            await db.Database.SqlQuery<string>($"SELECT format AS \"Value\" FROM interviews").ToListAsync(Ct));
        var error = await Assert.ThrowsAsync<PostgresException>(
            () => db.Database.ExecuteSqlAsync($"UPDATE interviews SET format = 'x'", Ct));
        Assert.Equal("ck_interviews_format", error.ConstraintName);
    }

    private static Task<int> NewColumnCountAsync(AppDbContext db) =>
        db.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM information_schema.columns
            WHERE table_schema = 'public'
              AND ((table_name = 'interviews' AND column_name = 'format')
                OR (table_name = 'interview_turns' AND column_name IN ('design_stage', 'answer_board')))
            """).SingleAsync(Ct);

    private static async Task SeedInterviewAsync(AppDbContext db)
    {
        // An isolated database is migrated only; profiles come from the publisher.
        var published = await new CareerProfilePublisher(db, TimeProvider.System)
            .PublishAsync(RepoPaths.CareerProfileContent, Ct);
        Assert.True(published.Succeeded);
        var version = await db.CareerProfileVersions.Include(row => row.CareerProfile)
            .FirstAsync(row => row.CareerProfile.ProfileKey == "ai-engineer", Ct);
        var now = DateTimeOffset.UtcNow;
        db.Interviews.Add(new Interview
        {
            Id = Guid.NewGuid(),
            CareerProfileKey = version.CareerProfile.ProfileKey,
            CareerProfileId = version.CareerProfileId,
            CareerProfileVersionId = version.Id,
            ProfileVersionNumber = version.VersionNumber,
            RubricVersion = version.RubricVersion,
            Mode = InterviewModes.Interview,
            Channel = InterviewChannels.Text,
            TargetLevel = InterviewTargetLevels.Mid,
            StartingLevel = InterviewTargetLevels.Mid,
            TargetRoleTitle = "Engineer",
            DurationLimitMinutes = 30,
            LastCheckpointAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        });
        await db.SaveChangesAsync(Ct);
    }
}
