using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Deletion;

// Isolates every deletion test: clears the rows the shared factory data would leak, and restores
// the settings/profile singletons the all-data test resets.
[Collection("api")]
public abstract class DeletionTestBase(ApiFactory factory) : IAsyncLifetime
{
    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    protected ApiFactory Factory { get; } = factory;

    protected InMemoryDocumentStorage Storage { get; } = new();

    protected FakeAiProvider Ai { get; } = new();

    public async ValueTask InitializeAsync()
    {
        await using var db = Factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync(
            $"""
            DELETE FROM deletion_tombstones;
            DELETE FROM certificates;
            DELETE FROM knowledge_check_attempts;
            DELETE FROM study_workspaces;
            DELETE FROM interview_drill_progress;
            DELETE FROM interview_drill_drafts;
            DELETE FROM prep_bank_progress;
            DELETE FROM project_progress_items;
            DELETE FROM glossary_term_progress;
            DELETE FROM answer_coach_evaluations;
            DELETE FROM review_completions;
            DELETE FROM prep_briefs;
            DELETE FROM coding_attempts;
            DELETE FROM practice_drills;
            DELETE FROM interview_turn_hints;
            DELETE FROM interview_turns;
            DELETE FROM interviews;
            DELETE FROM learning_recommendation_sources;
            DELETE FROM skill_assessments;
            DELETE FROM learning_recommendations;
            DELETE FROM learning_plan_items;
            DELETE FROM job_description_versions;
            DELETE FROM job_interviews;
            DELETE FROM job_descriptions;
            DELETE FROM resume_versions;
            DELETE FROM resumes;
            DELETE FROM document_analysis_cache;
            DELETE FROM ai_usage_ledger;
            UPDATE app_settings SET theme_preference = 'system',
                monthly_budget_php = 1000, default_duration_minutes = 30,
                ai_consent_at = now(), ai_consent_version = '2026-12-24-leaderboards', ai_consent_withdrawn_at = NULL;
            UPDATE developer_profile SET display_name = NULL, "current_role" = NULL, years_experience = NULL,
                default_target_level = NULL;
            """,
            Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    protected WebApplicationFactory<Program> Host() => Factory.WithDocumentFakes(Ai, Storage);

    protected static string Hash(char value) => new(value, 64);

    protected static async Task<Interview> SeedInterviewAsync(
        AppDbContext db,
        string status,
        Guid? jobVersionId = null,
        Guid? resumeVersionId = null,
        Guid? reservationEntryId = null,
        DateTimeOffset? checkpointAt = null)
    {
        var profile = await db.CareerProfiles.OrderBy(profile => profile.ProfileKey).FirstAsync(Ct);
        var version = await db.CareerProfileVersions
            .FirstAsync(version => version.CareerProfileId == profile.Id, Ct);
        var now = DateTimeOffset.UtcNow;
        var interview = new Interview
        {
            Id = Guid.NewGuid(),
            Status = status,
            CareerProfileKey = profile.ProfileKey,
            CareerProfileId = profile.Id,
            CareerProfileVersionId = version.Id,
            ProfileVersionNumber = version.VersionNumber,
            RubricVersion = version.RubricVersion,
            JobDescriptionVersionId = jobVersionId,
            ResumeVersionId = resumeVersionId,
            Mode = InterviewModes.Interview,
            Channel = InterviewChannels.Text,
            TargetLevel = InterviewTargetLevels.Mid,
            StartingLevel = InterviewTargetLevels.Mid,
            TargetRoleTitle = "Engineer",
            DurationLimitMinutes = 30,
            Plan = "{}",
            LastCheckpointAt = checkpointAt ?? now,
            EndedAt = status == InterviewStatuses.Ended ? now : null,
            CreatedAt = now,
            UpdatedAt = now,
            ReservationLedgerEntryId = reservationEntryId,
        };

        db.Interviews.Add(interview);
        await db.SaveChangesAsync(Ct);
        return interview;
    }

    protected static async Task<Guid> SeedJobDescriptionAsync(AppDbContext db, params string[] textHashes)
    {
        var now = DateTimeOffset.UtcNow;
        var job = new JobDescription
        {
            Id = Guid.NewGuid(),
            Title = "Engineer",
            Status = "active",
            LatestVersionNumber = textHashes.Length,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.JobDescriptions.Add(job);
        for (var index = 0; index < textHashes.Length; index++)
        {
            db.JobDescriptionVersions.Add(new JobDescriptionVersion
            {
                Id = Guid.NewGuid(),
                JobDescriptionId = job.Id,
                VersionNumber = index + 1,
                RawText = "text",
                AnalysisStatus = AnalysisStatuses.Completed,
                TextHash = textHashes[index],
                CreatedAt = now,
                UpdatedAt = now,
            });
        }

        await db.SaveChangesAsync(Ct);
        return job.Id;
    }

    protected async Task<Guid> SeedResumeAsync(AppDbContext db, params string[] textHashes)
    {
        var now = DateTimeOffset.UtcNow;
        var resume = new Resume
        {
            Id = Guid.NewGuid(),
            DisplayName = "cv",
            Status = "active",
            LatestVersionNumber = textHashes.Length,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Resumes.Add(resume);
        for (var index = 0; index < textHashes.Length; index++)
        {
            var version = new ResumeVersion
            {
                Id = Guid.NewGuid(),
                ResumeId = resume.Id,
                VersionNumber = index + 1,
                OriginalFileName = "cv.pdf",
                ContentType = "application/pdf",
                FileSizeBytes = 1,
                FileHash = new string('a', 64),
                ExtractionStatus = "completed",
                AnalysisStatus = AnalysisStatuses.Completed,
                TextHash = textHashes[index],
                CreatedAt = now,
                UpdatedAt = now,
            };
            version.R2ObjectKey = $"resumes/{resume.Id}/{version.Id}.pdf";
            Storage.Objects[version.R2ObjectKey] = [1, 2, 3];
            db.ResumeVersions.Add(version);
        }

        await db.SaveChangesAsync(Ct);
        return resume.Id;
    }

    protected static Task SeedCacheAsync(AppDbContext db, string kind, string textHash) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO document_analysis_cache (
                user_id, kind, text_hash, parser_version, prompt_version, model_id, analysis, edited, created_at, updated_at)
            VALUES ({AppDbContext.LegacyOwnerId}, {kind}, {textHash}, 'parser', 'prompt', 'test-economy', jsonb_build_object(), false, now(), now())
            """,
            Ct);

    protected static Task SeedReservationAsync(AppDbContext db, Guid id, string status = "reserved") =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO ai_usage_ledger (
                id, user_id, operation_id, task_alias, provider, model_id, input_tokens, output_tokens,
                thinking_tokens, estimated_cost_usd, fx_php_per_usd, estimated_cost_php, reservation_status,
                rate_card_version, usage_metadata, created_at, reconciled_at)
            VALUES ({id}, {AppDbContext.LegacyOwnerId}, {"interview:" + id + ":reservation"}, 'interview.reservation', 'google_gemini',
                'test-reasoning', 0, 0, 0, 0.1, 56.5, 5.65, {status}, 'test-card', jsonb_build_object(), now(),
                CASE WHEN {status} = 'reserved' THEN NULL ELSE now() END)
            """,
            Ct);
}



