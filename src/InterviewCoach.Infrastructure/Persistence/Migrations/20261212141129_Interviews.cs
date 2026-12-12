using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Interviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "default_duration_minutes",
                table: "app_settings",
                type: "integer",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.AddColumn<decimal>(
                name: "monthly_budget_php",
                table: "app_settings",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 1000m);

            migrationBuilder.AddUniqueConstraint(
                name: "ak_career_profile_versions_id_career_profile_id",
                table: "career_profile_versions",
                columns: new[] { "id", "career_profile_id" });

            migrationBuilder.CreateTable(
                name: "interviews",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "ready"),
                    paused_reason = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    career_profile_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    career_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    career_profile_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    profile_version_number = table.Column<int>(type: "integer", nullable: false),
                    rubric_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    job_description_version_id = table.Column<Guid>(type: "uuid", nullable: true),
                    resume_version_id = table.Column<Guid>(type: "uuid", nullable: true),
                    mode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    channel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    target_level = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    starting_level = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    target_role_title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    duration_limit_minutes = table.Column<int>(type: "integer", nullable: false),
                    plan = table.Column<string>(type: "jsonb", nullable: false),
                    active_seconds = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    reservation_spend_baseline_php = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false, defaultValue: 0m),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_checkpoint_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    reservation_ledger_entry_id = table.Column<Guid>(type: "uuid", nullable: true),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    abandoned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    expired_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_interviews", x => x.id);
                    table.CheckConstraint("ck_interviews_active_seconds", "active_seconds >= 0");
                    table.CheckConstraint("ck_interviews_channel", "channel IN ('text','voice')");
                    table.CheckConstraint("ck_interviews_duration_limit_minutes", "duration_limit_minutes IN (15,30,45,60,90,120)");
                    table.CheckConstraint("ck_interviews_mode", "mode IN ('interview','learning')");
                    table.CheckConstraint("ck_interviews_paused_reason", "paused_reason IN ('budget')");
                    table.CheckConstraint("ck_interviews_starting_level", "starting_level IN ('junior','mid','senior','architect')");
                    table.CheckConstraint("ck_interviews_status", "status IN ('ready','active','paused','interrupted','expired','ended','abandoned')");
                    table.CheckConstraint("ck_interviews_target_level", "target_level IN ('junior','mid','senior','architect','ai_assessed')");
                    table.ForeignKey(
                        name: "fk_interviews_ai_usage_ledger_reservation_ledger_entry_id",
                        column: x => x.reservation_ledger_entry_id,
                        principalTable: "ai_usage_ledger",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_interviews_career_profile_versions_career_profile_version_i",
                        columns: x => new { x.career_profile_version_id, x.career_profile_id },
                        principalTable: "career_profile_versions",
                        principalColumns: new[] { "id", "career_profile_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_interviews_job_description_versions_job_description_version",
                        column: x => x.job_description_version_id,
                        principalTable: "job_description_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_interviews_resume_versions_resume_version_id",
                        column: x => x.resume_version_id,
                        principalTable: "resume_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX ux_interviews_one_open ON interviews ((true)) WHERE status IN ('ready','active','paused','interrupted');");

            migrationBuilder.CreateTable(
                name: "interview_turns",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    interview_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequence = table.Column<int>(type: "integer", nullable: false),
                    question = table.Column<string>(type: "text", nullable: false),
                    answer = table.Column<string>(type: "text", nullable: true),
                    competency_key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    is_follow_up = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    question_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    answer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    answered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_interview_turns", x => x.id);
                    table.ForeignKey(
                        name: "fk_interview_turns_interviews_interview_id",
                        column: x => x.interview_id,
                        principalTable: "interviews",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "app_settings",
                keyColumn: "id",
                keyValue: (short)1,
                columns: new[] { "default_duration_minutes", "monthly_budget_php" },
                values: new object[] { 30, 1000m });

            migrationBuilder.AddCheckConstraint(
                name: "ck_app_settings_default_duration_minutes",
                table: "app_settings",
                sql: "default_duration_minutes IN (15,30,45,60,90,120)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_app_settings_monthly_budget_php",
                table: "app_settings",
                sql: "monthly_budget_php BETWEEN 500 AND 1000");

            migrationBuilder.CreateIndex(
                name: "ix_interview_turns_interview_id_answer_id",
                table: "interview_turns",
                columns: new[] { "interview_id", "answer_id" },
                unique: true,
                filter: "answer_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_interview_turns_interview_id_sequence",
                table: "interview_turns",
                columns: new[] { "interview_id", "sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_interviews_career_profile_version_id_career_profile_id",
                table: "interviews",
                columns: new[] { "career_profile_version_id", "career_profile_id" });

            migrationBuilder.CreateIndex(
                name: "ix_interviews_job_description_version_id",
                table: "interviews",
                column: "job_description_version_id");

            migrationBuilder.CreateIndex(
                name: "ix_interviews_reservation_ledger_entry_id",
                table: "interviews",
                column: "reservation_ledger_entry_id");

            migrationBuilder.CreateIndex(
                name: "ix_interviews_resume_version_id",
                table: "interviews",
                column: "resume_version_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX ux_interviews_one_open;");

            migrationBuilder.DropTable(
                name: "interview_turns");

            migrationBuilder.DropTable(
                name: "interviews");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_career_profile_versions_id_career_profile_id",
                table: "career_profile_versions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_app_settings_default_duration_minutes",
                table: "app_settings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_app_settings_monthly_budget_php",
                table: "app_settings");

            migrationBuilder.DropColumn(
                name: "default_duration_minutes",
                table: "app_settings");

            migrationBuilder.DropColumn(
                name: "monthly_budget_php",
                table: "app_settings");
        }
    }
}
