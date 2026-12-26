using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.JobInterviews;
using InterviewCoach.Domain.PrepBriefs;
using InterviewCoach.Infrastructure.CareerProfiles;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class InterviewRecordMigrationTests(ApiFactory factory)
{
    private static readonly DateTimeOffset SeededAt = new(2026, 12, 20, 0, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Down_removes_the_record_and_its_drills_and_up_runs_again()
    {
        var connectionString = await factory.CreateIsolatedDatabaseAsync();
        await using var db = factory.CreateDbContext(connectionString);
        var migrations = db.Database.GetMigrations().ToList();
        var migration = migrations.Single(name => name.EndsWith("_AddInterviewRecords", StringComparison.Ordinal));
        var previous = migrations[migrations.IndexOf(migration) - 1];
        var seeded = await SeedAsync(db);
        db.PracticeDrills.Add(Drill(seeded, questionId: seeded.QuestionId));
        var briefDrill = Drill(seeded, briefId: seeded.BriefId);
        db.PracticeDrills.Add(briefDrill);
        await db.SaveChangesAsync(Ct);

        await db.GetService<IMigrator>().MigrateAsync(previous, Ct);

        Assert.False(await TableExistsAsync(db));
        Assert.Equal(0, await NewColumnCountAsync(db));
        Assert.Equal(
            [briefDrill.Id],
            await db.Database.SqlQuery<Guid>($"SELECT id AS \"Value\" FROM practice_drills").ToListAsync(Ct));
        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlAsync(
            $"UPDATE practice_drills SET source_prep_brief_id = NULL, source_question_index = NULL", Ct));
        Assert.Equal("23514", error.SqlState);

        await db.GetService<IMigrator>().MigrateAsync(migration, Ct);

        Assert.True(await TableExistsAsync(db));
        Assert.Equal(4, await NewColumnCountAsync(db));
    }

    [Fact]
    public async Task A_drill_needs_exactly_one_source()
    {
        var connectionString = await factory.CreateIsolatedDatabaseAsync();
        Seeded seeded;
        await using (var db = factory.CreateDbContext(connectionString))
        {
            seeded = await SeedAsync(db);
        }

        var both = Drill(seeded, questionId: seeded.QuestionId, briefId: seeded.BriefId);
        var none = Drill(seeded);
        foreach (var drill in new[] { both, none })
        {
            await using var db = factory.CreateDbContext(connectionString);
            db.PracticeDrills.Add(drill);
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
            var postgres = Assert.IsType<PostgresException>(error.InnerException);
            Assert.Equal("ck_practice_drills_source", postgres.ConstraintName);
        }

        // Raw SQL: the ownership guard would refuse a made-up turn before the constraint sees it.
        await using var update = factory.CreateDbContext(connectionString);
        update.PracticeDrills.Add(Drill(seeded, questionId: seeded.QuestionId));
        await update.SaveChangesAsync(Ct);
        var mixed = await Assert.ThrowsAsync<PostgresException>(() => update.Database.ExecuteSqlRawAsync(
            "UPDATE practice_drills SET source_interview_id = gen_random_uuid(), source_turn_id = gen_random_uuid()", Ct));
        Assert.Equal("ck_practice_drills_source", mixed.ConstraintName);
    }

    private static Task<bool> TableExistsAsync(AppDbContext db) =>
        db.Database.SqlQuery<bool>($"SELECT to_regclass('public.job_interview_questions') IS NOT NULL AS \"Value\"")
            .SingleAsync(Ct);

    private static Task<int> NewColumnCountAsync(AppDbContext db) =>
        db.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM information_schema.columns
            WHERE table_schema = 'public'
              AND ((table_name = 'job_interviews' AND column_name IN ('result', 'notes', 'recorded_at'))
                OR (table_name = 'practice_drills' AND column_name = 'source_job_interview_question_id'))
            """).SingleAsync(Ct);

    private static PracticeDrill Drill(Seeded seeded, Guid? questionId = null, Guid? briefId = null) => new()
    {
        Id = Guid.NewGuid(),
        SourceJobInterviewQuestionId = questionId,
        SourcePrepBriefId = briefId,
        SourceQuestionIndex = briefId is null ? null : 0,
        CareerProfileId = seeded.CareerProfileId,
        CareerProfileVersionId = seeded.CareerProfileVersionId,
        Question = "How did you handle the outage?",
        CompetencyKey = "prep-brief",
        QuestionType = "concept",
        TargetLevel = "mid",
        JudgedLevel = "mid",
        CreatedAt = SeededAt,
        UpdatedAt = SeededAt,
    };

    private static async Task<Seeded> SeedAsync(AppDbContext db)
    {
        // An isolated database is migrated only; profiles come from the publisher.
        var published = await new CareerProfilePublisher(db, TimeProvider.System)
            .PublishAsync(RepoPaths.CareerProfileContent, Ct);
        Assert.True(published.Succeeded);
        var version = await db.CareerProfileVersions.Include(row => row.CareerProfile)
            .FirstAsync(row => row.CareerProfile.ProfileKey == "ai-engineer", Ct);
        var profile = version.CareerProfile;
        var interview = new JobInterview
        {
            Id = Guid.NewGuid(),
            CareerProfileKey = profile.ProfileKey,
            TargetLevel = "mid",
            Label = "Panel",
            RoundType = JobInterviewRoundTypes.Technical,
            InterviewDate = new DateOnly(2026, 12, 20),
            HoursPerWeek = 5,
            Status = JobInterviewStatuses.Done,
            Result = JobInterviewResults.Waiting,
            Notes = "Notes",
            RecordedAt = SeededAt,
            CreatedAt = SeededAt,
            UpdatedAt = SeededAt,
        };
        var question = new JobInterviewQuestion
        {
            Id = Guid.NewGuid(),
            JobInterviewId = interview.Id,
            Sequence = 1,
            Question = "How did you handle the outage?",
            QuestionType = JobInterviewQuestionTypes.Technical,
            CreatedAt = SeededAt,
            UpdatedAt = SeededAt,
        };
        var job = new JobDescription
        {
            Id = Guid.NewGuid(),
            Title = "Engineer",
            Status = "active",
            LatestVersionNumber = 1,
            CreatedAt = SeededAt,
            UpdatedAt = SeededAt,
        };
        var jobVersion = new JobDescriptionVersion
        {
            Id = Guid.NewGuid(),
            JobDescriptionId = job.Id,
            VersionNumber = 1,
            RawText = "Build APIs.",
            Analysis = "{}",
            AnalysisStatus = "completed",
            ParserVersion = "paste-1",
            PromptVersion = "jd-analysis-1",
            ModelId = "test-economy",
            CreatedAt = SeededAt,
            UpdatedAt = SeededAt,
        };
        var brief = new PrepBrief
        {
            Id = Guid.NewGuid(),
            JobDescriptionVersionId = jobVersion.Id,
            CareerProfileId = profile.Id,
            InputHash = new string('a', 64),
            PromptVersion = "prep-brief-1",
            ModelId = "test-reasoning",
            Content = "{}",
            CreatedAt = SeededAt,
            UpdatedAt = SeededAt,
        };
        db.AddRange(interview, job, jobVersion, brief);
        await db.SaveChangesAsync(Ct);
        db.JobInterviewQuestions.Add(question);
        await db.SaveChangesAsync(Ct);
        return new Seeded(profile.Id, version.Id, question.Id, brief.Id);
    }

    private sealed record Seeded(Guid CareerProfileId, Guid CareerProfileVersionId, Guid QuestionId, Guid BriefId);
}
