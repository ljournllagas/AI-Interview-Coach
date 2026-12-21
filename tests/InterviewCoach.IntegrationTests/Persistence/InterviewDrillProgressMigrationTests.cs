using InterviewCoach.Domain.Drills;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class InterviewDrillProgressMigrationTests(ApiFactory factory) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM interview_drill_progress;", Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM interview_drill_progress;", Ct);
    }

    [Fact]
    public async Task Table_has_expected_columns_check_indexes_and_delete_rules()
    {
        await using var db = factory.CreateDbContext();

        var columns = await db.Database.SqlQuery<string>($"""
            SELECT column_name
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'interview_drill_progress'
            """).ToListAsync(Ct);
        Assert.Equal(
            [
                "competency_key",
                "created_at",
                "drill_id",
                "id",
                "profile_key",
                "rating",
                "updated_at",
                "user_id",
            ],
            columns.Order(StringComparer.Ordinal));

        var checks = await db.Database.SqlQuery<string>($"""
            SELECT conname || ':' || pg_get_constraintdef(oid)
            FROM pg_constraint
            WHERE conname = 'ck_interview_drill_progress_rating'
            """).ToListAsync(Ct);
        var check = Assert.Single(checks);
        Assert.Contains("'needs-practice'", check);
        Assert.Contains("'solid'", check);
        Assert.Contains("'strong'", check);

        var indexes = await db.Database.SqlQuery<string>($"""
            SELECT indexname || ':' || indexdef FROM pg_indexes
            WHERE tablename = 'interview_drill_progress'
            """).ToListAsync(Ct);
        var indexesByKey = indexes.ToDictionary(value => value.Split(':')[0], value => value);
        Assert.Contains("UNIQUE", indexesByKey["ux_interview_drill_progress_user_profile_drill"], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("(user_id, profile_key, drill_id)", indexesByKey["ux_interview_drill_progress_user_profile_drill"]);
        Assert.Contains("ix_interview_drill_progress_user_id", indexesByKey.Keys);

        var fks = await db.Database.SqlQuery<string>($"""
            SELECT tc.table_name || '->' || ccu.table_name || ':' || rc.delete_rule
            FROM information_schema.referential_constraints rc
            JOIN information_schema.table_constraints tc
              ON tc.constraint_name = rc.constraint_name AND tc.constraint_schema = rc.constraint_schema
            JOIN information_schema.constraint_column_usage ccu
              ON ccu.constraint_name = tc.constraint_name AND ccu.constraint_schema = tc.constraint_schema
            WHERE tc.table_name = 'interview_drill_progress'
            """).ToListAsync(Ct);
        Assert.Contains("interview_drill_progress->users:CASCADE", fks);
        Assert.DoesNotContain(fks, fk => fk.Contains("career_profiles", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Round_trip_persists_and_loads_a_rating()
    {
        var id = Guid.NewGuid();
        var seededAt = new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            db.InterviewDrillProgress.Add(new InterviewDrillProgress
            {
                Id = id,
                ProfileKey = "ai-engineer",
                DrillId = "ai-rag-retrieval-quality",
                CompetencyKey = "ai.retrieval-search",
                Rating = InterviewDrillRatings.Solid,
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            });
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            var row = await db.InterviewDrillProgress.SingleAsync(Ct);
            Assert.Equal(id, row.Id);
            Assert.Equal("ai-engineer", row.ProfileKey);
            Assert.Equal("ai-rag-retrieval-quality", row.DrillId);
            Assert.Equal("ai.retrieval-search", row.CompetencyKey);
            Assert.Equal(InterviewDrillRatings.Solid, row.Rating);
            Assert.Equal(seededAt, row.CreatedAt);
            Assert.Equal(seededAt, row.UpdatedAt);
        }
    }

    [Fact]
    public async Task Check_constraint_rejects_an_unknown_rating()
    {
        await using var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId);
        db.InterviewDrillProgress.Add(new InterviewDrillProgress
        {
            Id = Guid.NewGuid(),
            ProfileKey = "ai-engineer",
            DrillId = "ai-rag-retrieval-quality",
            CompetencyKey = "ai.retrieval-search",
            Rating = "amazing",
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
        Assert.Equal("23514", Assert.IsType<PostgresException>(exception.InnerException).SqlState);
    }

    [Fact]
    public async Task Unique_index_rejects_duplicate_user_profile_and_drill()
    {
        var seededAt = new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            db.InterviewDrillProgress.Add(new InterviewDrillProgress
            {
                Id = Guid.NewGuid(),
                ProfileKey = "ai-engineer",
                DrillId = "ai-rag-retrieval-quality",
                CompetencyKey = "ai.retrieval-search",
                Rating = InterviewDrillRatings.Solid,
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            });
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            db.InterviewDrillProgress.Add(new InterviewDrillProgress
            {
                Id = Guid.NewGuid(),
                ProfileKey = "ai-engineer",
                DrillId = "ai-rag-retrieval-quality",
                CompetencyKey = "ai.retrieval-search",
                Rating = InterviewDrillRatings.Strong,
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            });

            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
            Assert.Equal("23505", Assert.IsType<PostgresException>(exception.InnerException).SqlState);
        }
    }
}
