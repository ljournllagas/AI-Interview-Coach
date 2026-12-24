using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLeaderboards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "google_name",
                table: "users",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "coding_solution_views",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    career_profile_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    challenge_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    first_viewed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_coding_solution_views", x => new { x.user_id, x.career_profile_key, x.challenge_key });
                    table.ForeignKey(
                        name: "fk_coding_solution_views_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "leaderboard_members",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name_option = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    generated_name = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    nickname = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    visible = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    notice_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    name_change_count = table.Column<int>(type: "integer", nullable: false),
                    name_change_window_start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    blocked_nicknames = table.Column<List<string>>(type: "text[]", nullable: false),
                    google_name_blocked = table.Column<bool>(type: "boolean", nullable: false),
                    email_blocked = table.Column<bool>(type: "boolean", nullable: false),
                    name_reset_pending = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_leaderboard_members", x => x.user_id);
                    table.CheckConstraint("ck_leaderboard_members_name_option", "name_option IN ('generated','nickname','google_name','email')");
                    table.ForeignKey(
                        name: "fk_leaderboard_members_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "leaderboard_name_reports",
                columns: table => new
                {
                    reporter_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reported_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reported_name = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_leaderboard_name_reports", x => new { x.reporter_user_id, x.reported_user_id, x.reported_name });
                    table.ForeignKey(
                        name: "fk_leaderboard_name_reports_users_reported_user_id",
                        column: x => x.reported_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_leaderboard_name_reports_users_reporter_user_id",
                        column: x => x.reporter_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "leaderboard_profile_visibility",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    career_profile_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    visible = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_leaderboard_profile_visibility", x => new { x.user_id, x.career_profile_key });
                    table.ForeignKey(
                        name: "fk_leaderboard_profile_visibility_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "score_events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    career_profile_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    source_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    interview_id = table.Column<Guid>(type: "uuid", nullable: true),
                    target_level = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    points = table.Column<int>(type: "integer", nullable: false),
                    week_start = table.Column<DateOnly>(type: "date", nullable: false),
                    earned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_score_events", x => x.id);
                    table.CheckConstraint("ck_score_events_interview", "(source = 'interview_report' AND interview_id IS NOT NULL AND target_level IS NOT NULL) OR (source <> 'interview_report' AND interview_id IS NULL AND target_level IS NULL)");
                    table.CheckConstraint("ck_score_events_points", "points > 0");
                    table.CheckConstraint("ck_score_events_source", "source IN ('coding_pass','interview_report')");
                    table.ForeignKey(
                        name: "fk_score_events_interviews_interview_id",
                        column: x => x.interview_id,
                        principalTable: "interviews",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_score_events_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_coding_solution_views_user_id",
                table: "coding_solution_views",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_leaderboard_members_generated_name",
                table: "leaderboard_members",
                column: "generated_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_leaderboard_members_public_id",
                table: "leaderboard_members",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_leaderboard_members_user_id",
                table: "leaderboard_members",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_leaderboard_name_reports_reported_user_id",
                table: "leaderboard_name_reports",
                column: "reported_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_leaderboard_name_reports_reporter_user_id",
                table: "leaderboard_name_reports",
                column: "reporter_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_leaderboard_profile_visibility_user_id",
                table: "leaderboard_profile_visibility",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_score_events_career_profile_key_week_start",
                table: "score_events",
                columns: new[] { "career_profile_key", "week_start" });

            migrationBuilder.CreateIndex(
                name: "ix_score_events_interview_id",
                table: "score_events",
                column: "interview_id");

            migrationBuilder.CreateIndex(
                name: "ix_score_events_user_id",
                table: "score_events",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ux_score_events_source",
                table: "score_events",
                columns: new[] { "user_id", "career_profile_key", "source", "source_key" },
                unique: true);

            // Nicknames are unique without regard to case. EF cannot model an expression index.
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX ux_leaderboard_members_nickname_normalized "
                + "ON leaderboard_members (lower(nickname)) WHERE nickname IS NOT NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "coding_solution_views");

            migrationBuilder.DropTable(
                name: "leaderboard_members");

            migrationBuilder.DropTable(
                name: "leaderboard_name_reports");

            migrationBuilder.DropTable(
                name: "leaderboard_profile_visibility");

            migrationBuilder.DropTable(
                name: "score_events");

            migrationBuilder.DropColumn(
                name: "google_name",
                table: "users");
        }
    }
}
