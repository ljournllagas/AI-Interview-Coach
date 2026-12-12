using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class EvaluationReportMigrationTests(ApiFactory factory)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Evaluation_and_report_tables_have_columns_indexes_and_status_check()
    {
        await using var db = factory.CreateDbContext();
        await using var tx = await db.Database.BeginTransactionAsync(Ct);

        var evaluationColumns = await db.Database.SqlQuery<string>($"""
            SELECT column_name FROM information_schema.columns
            WHERE table_name = 'answer_evaluations' AND column_name IN
              ('interview_id','turn_id','judged_level','rubric_version','scores','directive',
               'model_id','prompt_version','created_at','updated_at')
            """).ToListAsync(Ct);
        Assert.Equal(10, evaluationColumns.Count);

        var reportColumns = await db.Database.SqlQuery<string>($"""
            SELECT column_name FROM information_schema.columns
            WHERE table_name = 'interview_reports' AND column_name IN
              ('interview_id','version','status','report','coverage_partial','assessed_level',
               'model_id','prompt_version','created_at','updated_at')
            """).ToListAsync(Ct);
        Assert.Equal(10, reportColumns.Count);

        var indexes = await db.Database.SqlQuery<string>($"""
            SELECT indexdef FROM pg_indexes
            WHERE tablename IN ('answer_evaluations','interview_reports')
              AND indexname IN ('ix_answer_evaluations_turn_id','ix_interview_reports_interview_id_version')
            """).ToListAsync(Ct);
        Assert.Equal(2, indexes.Count);
        Assert.All(indexes, def => Assert.Contains("UNIQUE", def, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(indexes, def => def.Contains("(turn_id)"));
        Assert.Contains(indexes, def => def.Contains("(interview_id, version)"));

        var checks = await db.Database.SqlQuery<string>($"""
            SELECT pg_get_constraintdef(oid) FROM pg_constraint
            WHERE conname = 'ck_interview_reports_status'
            """).ToListAsync(Ct);
        var statusCheck = Assert.Single(checks);
        Assert.Contains("'pending'", statusCheck);
        Assert.Contains("'completed'", statusCheck);
        Assert.Contains("'failed'", statusCheck);

        var defaults = await db.Database.SqlQuery<string>($"""
            SELECT column_default FROM information_schema.columns
            WHERE table_name = 'interview_reports' AND column_name IN ('status','coverage_partial')
            """).ToListAsync(Ct);
        Assert.Equal(2, defaults.Count);
        Assert.Contains(defaults, value => value is not null && value.Contains("pending"));
        Assert.Contains(defaults, value => value is not null && value.Equals("false", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Evaluations_and_reports_cascade_with_the_interview()
    {
        await using var db = factory.CreateDbContext();

        var rules = await db.Database.SqlQuery<string>($"""
            SELECT rc.delete_rule
            FROM information_schema.referential_constraints rc
            JOIN information_schema.table_constraints tc
              ON tc.constraint_name = rc.constraint_name AND tc.constraint_schema = rc.constraint_schema
            WHERE tc.table_name IN ('answer_evaluations','interview_reports')
            """).ToListAsync(Ct);

        Assert.Equal(3, rules.Count);
        Assert.All(rules, rule => Assert.Equal("CASCADE", rule));
    }
}
