using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.PrepBriefs;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class PracticeDrillPersistenceTests(ApiFactory factory) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"""
            DELETE FROM study_workspaces;
            DELETE FROM prep_briefs;
            DELETE FROM coding_attempts;
            DELETE FROM practice_drills;
            DELETE FROM interview_turns;
            DELETE FROM interviews;
            DELETE FROM job_description_versions;
            DELETE FROM job_descriptions;
            DELETE FROM resume_versions;
            DELETE FROM resumes;
            """,
            Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Schema_creates_ready_drill_and_cascades_on_interview_delete()
    {
        Guid drillId;
        Guid interviewId;
        await using (var db = factory.CreateDbContext())
        {
            var seeded = await SeedAsync(db);
            interviewId = seeded.InterviewId;
            drillId = Guid.NewGuid();
            var now = new DateTimeOffset(2026, 12, 16, 0, 0, 0, TimeSpan.Zero);
            db.PracticeDrills.Add(new PracticeDrill
            {
                Id = drillId,
                SourceInterviewId = seeded.InterviewId,
                SourceTurnId = seeded.TurnId,
                CareerProfileId = seeded.CareerProfileId,
                CareerProfileVersionId = seeded.CareerProfileVersionId,
                Question = "How do you prevent deadlocks?",
                CompetencyKey = "dotnet.async-concurrency",
                QuestionType = "concept",
                TargetLevel = "mid",
                JudgedLevel = "mid",
                Status = PracticeDrillStatuses.Ready,
                CreatedAt = now,
                UpdatedAt = now,
            });
            await db.SaveChangesAsync(Ct);

            var read = await db.PracticeDrills.AsNoTracking().SingleAsync(row => row.Id == drillId, Ct);
            Assert.Equal("ready", read.Status);
            Assert.Equal(now, read.CreatedAt);
            Assert.Equal(now, read.UpdatedAt);

            await db.Interviews.Where(row => row.Id == interviewId).ExecuteDeleteAsync(Ct);
            Assert.Equal(0, await db.PracticeDrills.CountAsync(Ct));
        }
    }

    [Fact]
    public async Task Schema_rejects_unknown_status()
    {
        await using var db = factory.CreateDbContext();
        var seeded = await SeedAsync(db);
        var now = DateTimeOffset.UtcNow;
        db.PracticeDrills.Add(new PracticeDrill
        {
            Id = Guid.NewGuid(),
            SourceInterviewId = seeded.InterviewId,
            SourceTurnId = seeded.TurnId,
            CareerProfileId = seeded.CareerProfileId,
            CareerProfileVersionId = seeded.CareerProfileVersionId,
            Question = "Question",
            CompetencyKey = "dotnet.async-concurrency",
            QuestionType = "concept",
            TargetLevel = "mid",
            JudgedLevel = "mid",
            Status = "planned",
            CreatedAt = now,
            UpdatedAt = now,
        });

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));

        Assert.Equal("23514", Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [Fact]
    public async Task Schema_accepts_prep_brief_source_and_cascades_from_brief()
    {
        Guid drillId;
        Guid briefId;
        await using (var db = factory.CreateDbContext())
        {
            var seeded = await SeedAsync(db);
            briefId = await SeedPrepBriefAsync(db, seeded.CareerProfileId);
            drillId = Guid.NewGuid();
            var now = new DateTimeOffset(2026, 12, 16, 0, 0, 0, TimeSpan.Zero);
            db.PracticeDrills.Add(new PracticeDrill
            {
                Id = drillId,
                SourceInterviewId = null,
                SourceTurnId = null,
                SourcePrepBriefId = briefId,
                SourceQuestionIndex = 1,
                CareerProfileId = seeded.CareerProfileId,
                CareerProfileVersionId = seeded.CareerProfileVersionId,
                Question = "Tell me about a conflict.",
                CompetencyKey = "prep-brief",
                QuestionType = "behavioral",
                TargetLevel = "ai_assessed",
                JudgedLevel = "mid",
                Status = PracticeDrillStatuses.Ready,
                CreatedAt = now,
                UpdatedAt = now,
            });
            await db.SaveChangesAsync(Ct);

            var read = await db.PracticeDrills.AsNoTracking().SingleAsync(row => row.Id == drillId, Ct);
            Assert.Null(read.SourceInterviewId);
            Assert.Null(read.SourceTurnId);
            Assert.Equal(briefId, read.SourcePrepBriefId);
            Assert.Equal(1, read.SourceQuestionIndex);
            Assert.Equal("prep-brief", read.CompetencyKey);

            await db.PrepBriefs.Where(row => row.Id == briefId).ExecuteDeleteAsync(Ct);
            Assert.Equal(0, await db.PracticeDrills.CountAsync(Ct));
        }
    }

    [Fact]
    public async Task Schema_rejects_mixed_or_missing_source_shapes()
    {
        Guid briefId;
        Seeded seeded;
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedAsync(db);
            briefId = await SeedPrepBriefAsync(db, seeded.CareerProfileId);
        }

        var now = DateTimeOffset.UtcNow;
        await using (var mixed = factory.CreateDbContext())
        {
            mixed.PracticeDrills.Add(new PracticeDrill
            {
                Id = Guid.NewGuid(),
                SourceInterviewId = seeded.InterviewId,
                SourceTurnId = seeded.TurnId,
                SourcePrepBriefId = briefId,
                SourceQuestionIndex = 0,
                CareerProfileId = seeded.CareerProfileId,
                CareerProfileVersionId = seeded.CareerProfileVersionId,
                Question = "Question",
                CompetencyKey = "prep-brief",
                QuestionType = "behavioral",
                TargetLevel = "ai_assessed",
                JudgedLevel = "mid",
                Status = PracticeDrillStatuses.Ready,
                CreatedAt = now,
                UpdatedAt = now,
            });
            var mixedError = await Assert.ThrowsAsync<DbUpdateException>(() => mixed.SaveChangesAsync(Ct));
            Assert.Equal("23514", Assert.IsType<PostgresException>(mixedError.InnerException).SqlState);
        }

        await using (var empty = factory.CreateDbContext())
        {
            empty.PracticeDrills.Add(new PracticeDrill
            {
                Id = Guid.NewGuid(),
                SourceInterviewId = null,
                SourceTurnId = null,
                SourcePrepBriefId = null,
                SourceQuestionIndex = null,
                CareerProfileId = seeded.CareerProfileId,
                CareerProfileVersionId = seeded.CareerProfileVersionId,
                Question = "Question",
                CompetencyKey = "prep-brief",
                QuestionType = "behavioral",
                TargetLevel = "ai_assessed",
                JudgedLevel = "mid",
                Status = PracticeDrillStatuses.Ready,
                CreatedAt = now,
                UpdatedAt = now,
            });
            var emptyError = await Assert.ThrowsAsync<DbUpdateException>(() => empty.SaveChangesAsync(Ct));
            Assert.Equal("23514", Assert.IsType<PostgresException>(emptyError.InnerException).SqlState);
        }
    }

    private static async Task<Guid> SeedPrepBriefAsync(AppDbContext db, Guid profileId)
    {
        var now = new DateTimeOffset(2026, 12, 16, 0, 0, 0, TimeSpan.Zero);
        var job = new JobDescription
        {
            Id = Guid.NewGuid(),
            Title = "Backend Engineer",
            Company = "Acme",
            Status = "active",
            LatestVersionNumber = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.JobDescriptions.Add(job);
        var version = new JobDescriptionVersion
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
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.JobDescriptionVersions.Add(version);
        var brief = new PrepBrief
        {
            Id = Guid.NewGuid(),
            JobDescriptionVersionId = version.Id,
            ResumeVersionId = null,
            CareerProfileId = profileId,
            InputHash = new string('a', 64),
            PromptVersion = "prep-brief-1",
            ModelId = "test-reasoning",
            Content = """{"summary":"fit","requirements":[],"gaps":[],"likelyQuestions":[],"studyActions":[]}""",
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.PrepBriefs.Add(brief);
        await db.SaveChangesAsync(Ct);
        return brief.Id;
    }

    private static async Task<Seeded> SeedAsync(InterviewCoach.Infrastructure.Persistence.AppDbContext db)
    {
        var profile = await db.CareerProfiles.OrderBy(row => row.ProfileKey).FirstAsync(Ct);
        var version = await db.CareerProfileVersions
            .FirstAsync(row => row.CareerProfileId == profile.Id, Ct);
        var now = DateTimeOffset.UtcNow;
        var interview = new Interview
        {
            Id = Guid.NewGuid(),
            Status = InterviewStatuses.Ended,
            CareerProfileKey = profile.ProfileKey,
            CareerProfileId = profile.Id,
            CareerProfileVersionId = version.Id,
            ProfileVersionNumber = version.VersionNumber,
            RubricVersion = version.RubricVersion,
            Mode = InterviewModes.Interview,
            Channel = InterviewChannels.Text,
            TargetLevel = InterviewTargetLevels.Mid,
            StartingLevel = InterviewTargetLevels.Mid,
            TargetRoleTitle = "Engineer",
            DurationLimitMinutes = 30,
            Plan = "{}",
            LastCheckpointAt = now,
            EndedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Interviews.Add(interview);
        var turn = new InterviewTurn
        {
            Id = Guid.NewGuid(),
            InterviewId = interview.Id,
            Sequence = 1,
            Question = "How do you prevent deadlocks?",
            Answer = "Old answer.",
            AnswerId = Guid.NewGuid(),
            CompetencyKey = "dotnet.async-concurrency",
            QuestionType = "concept",
            CreatedAt = now,
            AnsweredAt = now,
        };
        db.InterviewTurns.Add(turn);
        await db.SaveChangesAsync(Ct);
        return new Seeded(interview.Id, turn.Id, profile.Id, version.Id);
    }

    private sealed record Seeded(
        Guid InterviewId,
        Guid TurnId,
        Guid CareerProfileId,
        Guid CareerProfileVersionId);
}
