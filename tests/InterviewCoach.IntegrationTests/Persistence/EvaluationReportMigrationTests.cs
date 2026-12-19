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

        var metadata = await db.Database.SqlQuery<string>($"""
            SELECT column_name || ':' || is_nullable || ':' || coalesce(character_maximum_length::text, '')
            FROM information_schema.columns
            WHERE table_name = 'answer_evaluations'
              AND column_name IN ('judged_level','rubric_version','model_id','prompt_version')
            """).ToListAsync(Ct);
        Assert.Contains("judged_level:NO:20", metadata);
        Assert.Contains("rubric_version:NO:40", metadata);
        Assert.Contains("model_id:NO:120", metadata);
        Assert.Contains("prompt_version:NO:40", metadata);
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

        var fks = await db.Database.SqlQuery<string>($"""
            SELECT tc.table_name || '->' || ccu.table_name
            FROM information_schema.table_constraints tc
            JOIN information_schema.constraint_column_usage ccu
              ON ccu.constraint_name = tc.constraint_name AND ccu.constraint_schema = tc.constraint_schema
            WHERE tc.constraint_type = 'FOREIGN KEY'
              AND tc.table_name IN ('answer_evaluations','interview_reports')
            """).ToListAsync(Ct);

        Assert.Equal(5, fks.Count);
        Assert.Contains("answer_evaluations->interviews", fks);
        Assert.Contains("answer_evaluations->interview_turns", fks);
        Assert.Contains("answer_evaluations->users", fks);
        Assert.Contains("interview_reports->interviews", fks);
        Assert.Contains("interview_reports->users", fks);
    }
}
