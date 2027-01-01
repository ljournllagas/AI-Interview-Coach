using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class InitialMigrationTests(ApiFactory api)
{
    [Fact]
    public async Task Creates_exactly_expected_tables()
    {
        await using var db = api.CreateDbContext();

        var tables = await db.Database
            .SqlQuery<string>($"SELECT table_name FROM information_schema.tables WHERE table_schema = 'public' AND table_name <> '__EFMigrationsHistory'")
            .ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            [
                "ai_usage_ledger",
                "answer_coach_attempts",
                "answer_coach_evaluations",
                "answer_evaluations",
                "app_settings",
                "audit_events",
                "career_competencies",
                "career_profile_versions",
                "career_profiles",
                "certificates",
                "coding_attempts",
                "coding_solution_views",
                "content_reports",
                "data_protection_keys",
                "deletion_tombstones",
                "developer_profile",
                "document_analysis_cache",
                "glossary_term_progress",
                "interview_drill_drafts",
                "interview_drill_progress",
                "interview_reports",
                "interview_transcript_segments",
                "interview_turn_hints",
                "interview_turns",
                "interviews",
                "job_description_versions",
                "job_descriptions",
                "job_interview_questions",
                "job_interviews",
                "knowledge_check_attempts",
                "leaderboard_blocks",
                "leaderboard_follows",
                "leaderboard_kudos",
                "leaderboard_members",
                "leaderboard_name_reports",
                "leaderboard_profile_visibility",
                "learning_plan_items",
                "learning_recommendation_sources",
                "learning_recommendations",
                "practice_drills",
                "prep_bank_progress",
                "prep_briefs",
                "profile_competencies",
                "profile_competency_skills",
                "project_progress_items",
                "resume_versions",
                "resumes",
                "review_completions",
                "rival_challenges",
                "score_checks",
                "score_events",
                "skill_assessments",
                "skill_catalog",
                "study_explain_back_attempts",
                "study_learning_records",
                "study_lessons",
                "study_quiz_attempts",
                "study_reference_docs",
                "study_resources",
                "study_workspaces",
                "user_career_profiles",
                "user_gemini_api_keys",
                "users",
            ],
            tables.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Seeds_singletons()
    {
        await using var db = api.CreateDbContext();

        var settings = await db.AppSettings.SingleAsync(TestContext.Current.CancellationToken);
        var profile = await db.DeveloperProfiles.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal("system", settings.ThemePreference);
    }

    [Fact]
    public async Task Ledger_has_rate_card_version_and_no_session_id()
    {
        await using var db = api.CreateDbContext();

        var columns = await db.Database
            .SqlQuery<string>($"SELECT column_name FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'ai_usage_ledger'")
            .ToListAsync(TestContext.Current.CancellationToken);

        Assert.Contains("rate_card_version", columns);
        Assert.DoesNotContain("session_id", columns);
    }
}

