using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class DeletionTombstoneMigrationTests(ApiFactory factory)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Deletion_tombstones_table_has_columns_and_unique_entity_pair()
    {
        await using var db = factory.CreateDbContext();

        var columns = await db.Database.SqlQuery<string>($"""
            SELECT column_name || ':' || is_nullable || ':' || coalesce(character_maximum_length::text, '')
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'deletion_tombstones'
            """).ToListAsync(Ct);

        Assert.Equal(6, columns.Count);
        Assert.Contains("id:NO:", columns);
        Assert.Contains("user_id:YES:", columns);
        Assert.Contains("entity_type:NO:80", columns);
        Assert.Contains("entity_id:NO:160", columns);
        Assert.Contains("deleted_at:NO:", columns);
        Assert.Contains("r2_ledger_key:YES:", columns);

        var indexes = await db.Database.SqlQuery<string>($"""
            SELECT indexdef FROM pg_indexes
            WHERE tablename = 'deletion_tombstones'
            """).ToListAsync(Ct);

        var pair = Assert.Single(indexes, def => def.Contains("(entity_type, entity_id)", StringComparison.Ordinal));
        Assert.Contains("UNIQUE", pair, StringComparison.OrdinalIgnoreCase);
    }
}
