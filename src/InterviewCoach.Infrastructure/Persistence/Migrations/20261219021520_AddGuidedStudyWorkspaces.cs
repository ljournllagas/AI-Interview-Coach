using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGuidedStudyWorkspaces : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "study_workspaces",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    topic = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    mission_markdown = table.Column<string>(type: "text", nullable: false),
                    notes_markdown = table.Column<string>(type: "text", nullable: false),
                    career_profile_id = table.Column<Guid>(type: "uuid", nullable: true),
                    competency_key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_study_workspaces", x => x.id);
                    table.ForeignKey(
                        name: "fk_study_workspaces_career_profiles_career_profile_id",
                        column: x => x.career_profile_id,
                        principalTable: "career_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "study_learning_records",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    study_workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    body_markdown = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_study_learning_records", x => x.id);
                    table.ForeignKey(
                        name: "fk_study_learning_records_study_workspaces_study_workspace_id",
                        column: x => x.study_workspace_id,
                        principalTable: "study_workspaces",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "study_reference_docs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    study_workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    body_markdown = table.Column<string>(type: "text", nullable: false),
                    citations = table.Column<string>(type: "jsonb", nullable: false),
                    prompt_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    model_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    input_hash = table.Column<string>(type: "char(64)", fixedLength: true, maxLength: 64, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_study_reference_docs", x => x.id);
                    table.ForeignKey(
                        name: "fk_study_reference_docs_study_workspaces_study_workspace_id",
                        column: x => x.study_workspace_id,
                        principalTable: "study_workspaces",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "study_resources",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    study_workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    url = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    notes = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_study_resources", x => x.id);
                    table.CheckConstraint("ck_study_resources_kind", "kind IN ('knowledge','community')");
                    table.ForeignKey(
                        name: "fk_study_resources_study_workspaces_study_workspace_id",
                        column: x => x.study_workspace_id,
                        principalTable: "study_workspaces",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "study_lessons",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    study_workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lesson_number = table.Column<int>(type: "integer", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    mission_tie = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    one_win = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    body_markdown = table.Column<string>(type: "text", nullable: false),
                    primary_resource_id = table.Column<Guid>(type: "uuid", nullable: true),
                    citations = table.Column<string>(type: "jsonb", nullable: false),
                    follow_up_reminder = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    quiz = table.Column<string>(type: "jsonb", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    prompt_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    model_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    input_hash = table.Column<string>(type: "char(64)", fixedLength: true, maxLength: 64, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_study_lessons", x => x.id);
                    table.CheckConstraint("ck_study_lessons_lesson_number", "lesson_number >= 1");
                    table.ForeignKey(
                        name: "fk_study_lessons_study_resources_primary_resource_id",
                        column: x => x.primary_resource_id,
                        principalTable: "study_resources",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_study_lessons_study_workspaces_study_workspace_id",
                        column: x => x.study_workspace_id,
                        principalTable: "study_workspaces",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "study_quiz_attempts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    study_lesson_id = table.Column<Guid>(type: "uuid", nullable: false),
                    answers = table.Column<string>(type: "jsonb", nullable: false),
                    correct_count = table.Column<int>(type: "integer", nullable: false),
                    total_count = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_study_quiz_attempts", x => x.id);
                    table.CheckConstraint("ck_study_quiz_attempts_counts", "total_count > 0 AND correct_count >= 0 AND correct_count <= total_count");
                    table.ForeignKey(
                        name: "fk_study_quiz_attempts_study_lessons_study_lesson_id",
                        column: x => x.study_lesson_id,
                        principalTable: "study_lessons",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_study_learning_records_workspace_id",
                table: "study_learning_records",
                column: "study_workspace_id");

            migrationBuilder.CreateIndex(
                name: "ix_study_lessons_primary_resource_id",
                table: "study_lessons",
                column: "primary_resource_id");

            migrationBuilder.CreateIndex(
                name: "ux_study_lessons_workspace_number",
                table: "study_lessons",
                columns: new[] { "study_workspace_id", "lesson_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_study_quiz_attempts_lesson_created_at",
                table: "study_quiz_attempts",
                columns: new[] { "study_lesson_id", "created_at", "id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "ix_study_reference_docs_workspace_id",
                table: "study_reference_docs",
                column: "study_workspace_id");

            migrationBuilder.CreateIndex(
                name: "ix_study_resources_workspace_id",
                table: "study_resources",
                column: "study_workspace_id");

            migrationBuilder.CreateIndex(
                name: "ix_study_workspaces_career_profile_id",
                table: "study_workspaces",
                column: "career_profile_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "study_learning_records");

            migrationBuilder.DropTable(
                name: "study_quiz_attempts");

            migrationBuilder.DropTable(
                name: "study_reference_docs");

            migrationBuilder.DropTable(
                name: "study_lessons");

            migrationBuilder.DropTable(
                name: "study_resources");

            migrationBuilder.DropTable(
                name: "study_workspaces");
        }
    }
}
