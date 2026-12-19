using System.Text.Json;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.PrepBriefs;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class PrepBriefPersistenceTests(ApiFactory factory) : IAsyncLifetime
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
            DELETE FROM skill_assessments;
            DELETE FROM learning_recommendation_sources;
            DELETE FROM learning_recommendations;
            DELETE FROM interview_turns;
            DELETE FROM interviews;
            DELETE FROM job_description_versions;
            DELETE FROM job_descriptions;
            DELETE FROM resume_versions;
            DELETE FROM resumes;
            DELETE FROM document_analysis_cache;
            DELETE FROM deletion_tombstones;
            DELETE FROM ai_usage_ledger;
            UPDATE app_settings SET ai_consent_at = now(), ai_consent_version = '2026-12-19',
                ai_consent_withdrawn_at = NULL;
            UPDATE developer_profile SET display_name = NULL, "current_role" = NULL, years_experience = NULL,
                default_career_profile_key = NULL, default_target_level = NULL;
            """,
            Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Schema_round_trips_nullable_resume_and_cascades_on_job_delete()
    {
        Seeded seeded;
        var briefId = Guid.NewGuid();
        await using (var db = factory.CreateDbContext())
        {
            seeded = await SeedAsync(db);
            var now = new DateTimeOffset(2026, 12, 16, 0, 0, 0, TimeSpan.Zero);
            db.PrepBriefs.Add(new PrepBrief
            {
                Id = briefId,
                JobDescriptionVersionId = seeded.JobVersionId,
                ResumeVersionId = null,
                CareerProfileId = seeded.ProfileId,
                InputHash = new string('a', 64),
                PromptVersion = "prep-brief-1",
                ModelId = "test-reasoning",
                Content = """{"summary":"fit"}""",
                CreatedAt = now,
                UpdatedAt = now,
            });
            await db.SaveChangesAsync(Ct);

            var read = await db.PrepBriefs.AsNoTracking().SingleAsync(row => row.Id == briefId, Ct);
            Assert.Null(read.ResumeVersionId);
            Assert.Equal(seeded.ProfileId, read.CareerProfileId);
            Assert.Equal(now, read.CreatedAt);
            Assert.Equal(now, read.UpdatedAt);
            using var content = JsonDocument.Parse(read.Content);
            Assert.Equal("fit", content.RootElement.GetProperty("summary").GetString());

            db.JobDescriptions.Remove(seeded.Job);
            await db.SaveChangesAsync(Ct);
        }

        await using var check = factory.CreateDbContext();
        Assert.Equal(0, await check.PrepBriefs.CountAsync(row => row.Id == briefId, Ct));
        Assert.Equal(0, await check.JobDescriptionVersions.CountAsync(Ct));
    }

    [Fact]
    public async Task Schema_cascades_on_resume_version_delete_and_restricts_profile_delete()
    {
        Guid resumeBriefId;
        Guid restrictedBriefId;
        Guid profileId;
        await using (var db = factory.CreateDbContext())
        {
            var seeded = await SeedAsync(db);
            profileId = Guid.NewGuid();
            var now = new DateTimeOffset(2026, 12, 16, 0, 0, 0, TimeSpan.Zero);
            resumeBriefId = Guid.NewGuid();
            db.PrepBriefs.Add(new PrepBrief
            {
                Id = resumeBriefId,
                JobDescriptionVersionId = seeded.JobVersionId,
                ResumeVersionId = seeded.ResumeVersion.Id,
                CareerProfileId = seeded.ProfileId,
                InputHash = new string('b', 64),
                PromptVersion = "prep-brief-1",
                ModelId = "test-reasoning",
                Content = """{"summary":"fit"}""",
                CreatedAt = now,
                UpdatedAt = now,
            });
            await db.SaveChangesAsync(Ct);

            db.ResumeVersions.Remove(seeded.ResumeVersion);
            await db.SaveChangesAsync(Ct);
            Assert.Equal(0, await db.PrepBriefs.CountAsync(row => row.Id == resumeBriefId, Ct));

            restrictedBriefId = Guid.NewGuid();
            var profileKey = $"temp-{profileId:N}";
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO career_profiles (
                    id, profile_key, display_name, description, lifecycle_status,
                    current_version_number, created_at, updated_at)
                VALUES ({profileId}, {profileKey}, 'Temp Profile', '', 'planned', NULL, {now}, {now})
                """,
                Ct);
            db.PrepBriefs.Add(new PrepBrief
            {
                Id = restrictedBriefId,
                JobDescriptionVersionId = seeded.JobVersionId,
                ResumeVersionId = null,
                CareerProfileId = profileId,
                InputHash = new string('c', 64),
                PromptVersion = "prep-brief-1",
                ModelId = "test-reasoning",
                Content = """{"summary":"fit"}""",
                CreatedAt = now,
                UpdatedAt = now,
            });
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = factory.CreateDbContext())
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() =>
                db.Database.ExecuteSqlAsync($"DELETE FROM career_profiles WHERE id = {profileId}", Ct));
            Assert.Equal("23503", error.SqlState);
            Assert.Contains("fk_prep_briefs_career_profiles", error.ConstraintName ?? string.Empty);
            Assert.Equal(1, await db.PrepBriefs.CountAsync(row => row.Id == restrictedBriefId, Ct));
            await db.PrepBriefs.Where(row => row.Id == restrictedBriefId).ExecuteDeleteAsync(Ct);
            await db.Database.ExecuteSqlAsync($"DELETE FROM career_profiles WHERE id = {profileId}", Ct);
        }
    }

    private static async Task<Seeded> SeedAsync(AppDbContext db)
    {
        var profile = await db.CareerProfiles
            .OrderBy(row => row.ProfileKey)
            .FirstAsync(Ct);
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
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.JobDescriptionVersions.Add(jobVersion);
        var resume = new Resume
        {
            Id = Guid.NewGuid(),
            DisplayName = "Backend CV",
            Status = "active",
            LatestVersionNumber = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Resumes.Add(resume);
        var resumeVersion = new ResumeVersion
        {
            Id = Guid.NewGuid(),
            ResumeId = resume.Id,
            VersionNumber = 1,
            R2ObjectKey = $"resumes/{resume.Id}/{Guid.NewGuid()}.pdf",
            OriginalFileName = "cv.pdf",
            ContentType = "application/pdf",
            FileSizeBytes = 1,
            FileHash = new string('a', 64),
            ExtractedText = "Six years of C#.",
            ExtractionStatus = "completed",
            Analysis = "{}",
            AnalysisStatus = "completed",
            ParserVersion = "parser",
            PromptVersion = "resume-analysis-1",
            ModelId = "test-economy",
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.ResumeVersions.Add(resumeVersion);
        await db.SaveChangesAsync(Ct);
        return new Seeded(job, jobVersion.Id, resumeVersion, profile.Id);
    }

    private sealed record Seeded(
        JobDescription Job,
        Guid JobVersionId,
        ResumeVersion ResumeVersion,
        Guid ProfileId);
}
