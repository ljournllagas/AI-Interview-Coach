using InterviewCoach.Api.Testing;
using InterviewCoach.Application.Coding;
using InterviewCoach.Domain.Coding;
using InterviewCoach.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.Api.Endpoints;

public static class TestResetEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/test/reset", Reset).AllowAnonymous();
        app.MapPost("/api/v1/test/coding-passes", AddCodingPasses).RequireAuthorization();
    }

    private sealed record CodingPasses(string[] ChallengeKeys);

    /// <summary>One passed attempt for each key, so that a browser test does not solve a whole track.</summary>
    private static async Task<IResult> AddCodingPasses(
        CodingPasses input,
        AppDbContext db,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        foreach (var key in input.ChallengeKeys)
        {
            var entry = CodingChallengeCatalog.Find(key);
            if (entry is null)
            {
                return Results.BadRequest();
            }

            db.CodingAttempts.Add(new CodingAttempt
            {
                Id = Guid.NewGuid(),
                ChallengeKey = entry.Challenge.Key,
                Language = entry.Challenge.Language,
                CareerProfileKey = entry.Challenge.CareerProfileKey,
                Code = "// seeded for a test",
                Status = "passed",
                PassedTests = 1,
                TotalTests = 1,
                // The attempt history reads these fields from the stored result.
                Result = """{"status":"passed","passedTests":1,"totalTests":1,"tests":[],"timedOut":false}""",
                CreatedAt = clock.GetUtcNow(),
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> Reset(
        AppDbContext db,
        InMemoryTestDocumentStorage storage,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var legacyOwner = AppDbContext.LegacyOwnerId;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        await db.Database.ExecuteSqlAsync(
            $"""
            TRUNCATE TABLE
                leaderboard_kudos, leaderboard_follows, leaderboard_blocks, rival_challenges,
                leaderboard_name_reports, score_events, coding_solution_views, leaderboard_profile_visibility,
                leaderboard_members, deletion_tombstones, audit_events, study_workspaces, interview_drill_progress, interview_drill_drafts, prep_bank_progress, project_progress_items, knowledge_check_attempts, certificates, glossary_term_progress, answer_coach_evaluations, answer_coach_attempts, review_completions, score_checks, content_reports,
                prep_briefs, practice_drills,
                coding_attempts, skill_assessments, learning_recommendation_sources,
                learning_recommendations, learning_plan_items, interview_transcript_segments,
                answer_evaluations, interview_reports, interview_turn_hints, interview_turns, interviews,
                job_interview_questions, job_interviews, job_description_versions, job_descriptions, resume_versions, resumes,
                document_analysis_cache, ai_usage_ledger, user_gemini_api_keys,
                user_career_profiles, app_settings, developer_profile, users
            CASCADE
            """,
            cancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO users (id, email, google_subject, is_legacy_owner, app_managed_key_enabled,
                app_managed_key_tier, created_at, updated_at)
            VALUES ({legacyOwner}, NULL, NULL, true, true, 'unknown', {now}, {now});
            INSERT INTO app_settings (user_id, theme_preference, monthly_budget_php, default_duration_minutes, updated_at)
            VALUES ({legacyOwner}, 'system', 1000, 30, {now});
            INSERT INTO developer_profile (user_id, updated_at)
            VALUES ({legacyOwner}, {now});
            """,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        storage.Reset();
        return Results.NoContent();
    }
}
