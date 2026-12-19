using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMultiUserAccountsAndUserKeys : Migration
    {
        private const string LegacyOwnerId = "00000000-0000-0000-0000-000000000001";

        private static readonly string[] OwnedTables =
        [
            "ai_usage_ledger",
            "app_settings",
            "answer_evaluations",
            "coding_attempts",
            "developer_profile",
            "document_analysis_cache",
            "interview_reports",
            "interview_transcript_segments",
            "interview_turns",
            "interviews",
            "job_description_versions",
            "job_descriptions",
            "learning_plan_items",
            "learning_recommendation_sources",
            "learning_recommendations",
            "practice_drills",
            "prep_briefs",
            "resume_versions",
            "resumes",
            "skill_assessments",
            "study_learning_records",
            "study_lessons",
            "study_quiz_attempts",
            "study_reference_docs",
            "study_resources",
            "study_workspaces",
        ];

        private static readonly string[] ApplicationSingletonTables = ["app_settings", "developer_profile"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DROP INDEX IF EXISTS ux_learning_recommendations_profile_dedupe;""");
            migrationBuilder.Sql("""DROP INDEX IF EXISTS ux_learning_plan_items_profile_competency;""");
            migrationBuilder.Sql("""DROP INDEX IF EXISTS ux_document_analysis_cache_key;""");
            migrationBuilder.Sql("""DROP INDEX IF EXISTS ix_ai_usage_ledger_operation_id;""");
            migrationBuilder.Sql("""DROP INDEX IF EXISTS ux_interviews_one_open;""");

            migrationBuilder.Sql("""
                CREATE TABLE users (
                    id uuid NOT NULL,
                    email character varying(320) NULL,
                    google_subject character varying(255) NULL,
                    is_legacy_owner boolean NOT NULL DEFAULT false,
                    app_managed_key_enabled boolean NOT NULL DEFAULT false,
                    app_managed_key_tier character varying(10) NOT NULL DEFAULT 'unknown',
                    app_managed_key_tier_observed_at timestamp with time zone NULL,
                    limited_mode_acknowledged_at timestamp with time zone NULL,
                    onboarding_completed_at timestamp with time zone NULL,
                    created_at timestamp with time zone NOT NULL,
                    updated_at timestamp with time zone NOT NULL,
                    last_signed_in_at timestamp with time zone NULL,
                    CONSTRAINT pk_users PRIMARY KEY (id),
                    CONSTRAINT ck_users_app_managed_key_tier CHECK (app_managed_key_tier IN ('free','paid','unknown'))
                );
                CREATE UNIQUE INDEX ix_users_email ON users (email);
                CREATE UNIQUE INDEX ix_users_google_subject ON users (google_subject);
                """);

            migrationBuilder.Sql($"""
                INSERT INTO users (id, email, google_subject, is_legacy_owner, app_managed_key_enabled,
                    app_managed_key_tier, created_at, updated_at)
                VALUES ('{LegacyOwnerId}', NULL, NULL, true, true, 'unknown', now(), now());
                """);

            migrationBuilder.Sql("""
                CREATE TABLE user_career_profiles (
                    user_id uuid NOT NULL,
                    career_profile_id uuid NOT NULL,
                    is_primary boolean NOT NULL,
                    selected_at timestamp with time zone NOT NULL,
                    CONSTRAINT pk_user_career_profiles PRIMARY KEY (user_id, career_profile_id),
                    CONSTRAINT fk_user_career_profiles_users_user_id FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE CASCADE,
                    CONSTRAINT fk_user_career_profiles_career_profiles_career_profile_id FOREIGN KEY (career_profile_id) REFERENCES career_profiles (id) ON DELETE RESTRICT
                );
                CREATE INDEX ix_user_career_profiles_career_profile_id ON user_career_profiles (career_profile_id);
                CREATE UNIQUE INDEX ux_user_career_profiles_primary ON user_career_profiles (user_id) WHERE is_primary;
                """);

            migrationBuilder.Sql("""
                CREATE TABLE user_gemini_api_keys (
                    id uuid NOT NULL DEFAULT gen_random_uuid(),
                    user_id uuid NOT NULL,
                    status character varying(20) NOT NULL DEFAULT 'active',
                    ciphertext bytea NULL,
                    nonce bytea NULL,
                    tag bytea NULL,
                    encryption_key_version integer NULL,
                    key_last4 character varying(4) NULL,
                    tier character varying(10) NOT NULL DEFAULT 'unknown',
                    tier_observed_at timestamp with time zone NULL,
                    verified_at timestamp with time zone NULL,
                    invalidated_at timestamp with time zone NULL,
                    revoked_at timestamp with time zone NULL,
                    created_at timestamp with time zone NOT NULL,
                    updated_at timestamp with time zone NOT NULL,
                    CONSTRAINT pk_user_gemini_api_keys PRIMARY KEY (id),
                    CONSTRAINT ck_user_gemini_api_keys_status CHECK (status IN ('active','invalid','revoked')),
                    CONSTRAINT ck_user_gemini_api_keys_tier CHECK (tier IN ('free','paid','unknown')),
                    CONSTRAINT fk_user_gemini_api_keys_users_user_id FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE CASCADE
                );
                CREATE UNIQUE INDEX ix_user_gemini_api_keys_user_id ON user_gemini_api_keys (user_id);
                """);

            foreach (var table in OwnedTables.Concat(["audit_events", "deletion_tombstones"]))
            {
                migrationBuilder.Sql($"""ALTER TABLE {table} ADD COLUMN user_id uuid NULL;""");
                migrationBuilder.Sql($"""UPDATE {table} SET user_id = '{LegacyOwnerId}' WHERE user_id IS NULL;""");
            }

            migrationBuilder.Sql($"""
                INSERT INTO user_career_profiles (user_id, career_profile_id, is_primary, selected_at)
                SELECT '{LegacyOwnerId}', cp.id, true, now()
                FROM developer_profile dp
                JOIN career_profiles cp ON cp.profile_key = dp.default_career_profile_key
                WHERE cp.lifecycle_status = 'active'
                ON CONFLICT DO NOTHING;
                """);

            migrationBuilder.Sql("ALTER TABLE app_settings DROP CONSTRAINT ck_app_settings_singleton;");
            migrationBuilder.Sql("ALTER TABLE app_settings DROP CONSTRAINT pk_app_settings;");
            migrationBuilder.Sql("ALTER TABLE app_settings DROP COLUMN id;");
            migrationBuilder.Sql("ALTER TABLE app_settings ADD CONSTRAINT pk_app_settings PRIMARY KEY (user_id);");
            migrationBuilder.Sql("ALTER TABLE developer_profile DROP CONSTRAINT ck_developer_profile_singleton;");
            migrationBuilder.Sql("ALTER TABLE developer_profile DROP CONSTRAINT pk_developer_profile;");
            migrationBuilder.Sql("ALTER TABLE developer_profile DROP COLUMN id;");
            migrationBuilder.Sql("ALTER TABLE developer_profile DROP COLUMN default_career_profile_key;");
            migrationBuilder.Sql("ALTER TABLE developer_profile ADD CONSTRAINT pk_developer_profile PRIMARY KEY (user_id);");

            foreach (var table in OwnedTables)
            {
                migrationBuilder.Sql($"""ALTER TABLE {table} ALTER COLUMN user_id SET NOT NULL;""");
                migrationBuilder.Sql($"""CREATE INDEX ix_{table}_user_id ON {table} (user_id);""");
                migrationBuilder.Sql($"""ALTER TABLE {table} ADD CONSTRAINT fk_{table}_users_user_id FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE CASCADE;""");
            }

            migrationBuilder.Sql("""CREATE UNIQUE INDEX ux_learning_recommendations_profile_dedupe ON learning_recommendations (user_id, career_profile_id, dedupe_key);""");
            migrationBuilder.Sql("""CREATE UNIQUE INDEX ux_learning_plan_items_profile_competency ON learning_plan_items (user_id, career_profile_id, competency_key);""");
            migrationBuilder.Sql("""CREATE UNIQUE INDEX ux_document_analysis_cache_key ON document_analysis_cache (user_id, kind, text_hash, parser_version, prompt_version, model_id);""");
            migrationBuilder.Sql("""CREATE UNIQUE INDEX ux_ai_usage_ledger_user_operation ON ai_usage_ledger (user_id, operation_id);""");
            migrationBuilder.Sql("""CREATE UNIQUE INDEX ux_interviews_one_open ON interviews (user_id) WHERE status IN ('ready','active','paused','interrupted');""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DROP INDEX IF EXISTS ux_interviews_one_open;""");

            foreach (var table in OwnedTables)
            {
                migrationBuilder.Sql($"""ALTER TABLE {table} DROP CONSTRAINT IF EXISTS fk_{table}_users_user_id;""");
                migrationBuilder.Sql($"""DROP INDEX IF EXISTS ix_{table}_user_id;""");
            }

            migrationBuilder.Sql("""DROP INDEX IF EXISTS ux_learning_recommendations_profile_dedupe;""");
            migrationBuilder.Sql("""DROP INDEX IF EXISTS ux_learning_plan_items_profile_competency;""");
            migrationBuilder.Sql("""DROP INDEX IF EXISTS ux_document_analysis_cache_key;""");
            migrationBuilder.Sql("""DROP INDEX IF EXISTS ux_ai_usage_ledger_user_operation;""");
            migrationBuilder.Sql("""DROP TABLE IF EXISTS user_career_profiles;""");
            migrationBuilder.Sql("""DROP TABLE IF EXISTS user_gemini_api_keys;""");

            migrationBuilder.Sql("DELETE FROM app_settings;");
            migrationBuilder.Sql("DELETE FROM developer_profile;");
            migrationBuilder.Sql("ALTER TABLE app_settings DROP CONSTRAINT pk_app_settings;");
            migrationBuilder.Sql("ALTER TABLE app_settings DROP COLUMN user_id;");
            migrationBuilder.Sql("ALTER TABLE app_settings ADD COLUMN id smallint NOT NULL;");
            migrationBuilder.Sql("ALTER TABLE app_settings ADD CONSTRAINT pk_app_settings PRIMARY KEY (id);");
            migrationBuilder.Sql("ALTER TABLE app_settings ADD CONSTRAINT ck_app_settings_singleton CHECK (id = 1);");
            migrationBuilder.Sql("""
                INSERT INTO app_settings (id, theme_preference, monthly_budget_php, default_duration_minutes, updated_at)
                VALUES (1, 'system', 1000, 30, now());
                """);
            migrationBuilder.Sql("ALTER TABLE developer_profile DROP CONSTRAINT pk_developer_profile;");
            migrationBuilder.Sql("ALTER TABLE developer_profile DROP COLUMN user_id;");
            migrationBuilder.Sql("ALTER TABLE developer_profile ADD COLUMN id smallint NOT NULL;");
            migrationBuilder.Sql("ALTER TABLE developer_profile ADD COLUMN default_career_profile_key character varying(80) NULL;");
            migrationBuilder.Sql("ALTER TABLE developer_profile ADD CONSTRAINT pk_developer_profile PRIMARY KEY (id);");
            migrationBuilder.Sql("ALTER TABLE developer_profile ADD CONSTRAINT ck_developer_profile_singleton CHECK (id = 1);");
            migrationBuilder.Sql("""
                INSERT INTO developer_profile (id, updated_at) VALUES (1, now());
                """);

            foreach (var table in OwnedTables.Where(table => table is not ("app_settings" or "developer_profile")))
            {
                migrationBuilder.Sql($"""ALTER TABLE {table} DROP COLUMN user_id;""");
            }

            migrationBuilder.Sql("ALTER TABLE audit_events DROP COLUMN user_id;");
            migrationBuilder.Sql("ALTER TABLE deletion_tombstones DROP COLUMN user_id;");
            migrationBuilder.Sql("DROP TABLE IF EXISTS users;");

            migrationBuilder.Sql("""CREATE UNIQUE INDEX ux_learning_recommendations_profile_dedupe ON learning_recommendations (career_profile_id, dedupe_key);""");
            migrationBuilder.Sql("""CREATE UNIQUE INDEX ux_learning_plan_items_profile_competency ON learning_plan_items (career_profile_id, competency_key);""");
            migrationBuilder.Sql("""CREATE UNIQUE INDEX ux_document_analysis_cache_key ON document_analysis_cache (kind, text_hash, parser_version, prompt_version, model_id);""");
            migrationBuilder.Sql("""CREATE UNIQUE INDEX ix_ai_usage_ledger_operation_id ON ai_usage_ledger (operation_id);""");
            migrationBuilder.Sql("""CREATE UNIQUE INDEX ux_interviews_one_open ON interviews ((true)) WHERE status IN ('ready','active','paused','interrupted');""");
        }
    }
}
