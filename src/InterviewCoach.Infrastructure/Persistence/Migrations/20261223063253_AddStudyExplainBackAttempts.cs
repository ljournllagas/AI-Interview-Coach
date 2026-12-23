using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStudyExplainBackAttempts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_review_completions_source",
                table: "review_completions");

            migrationBuilder.CreateTable(
                name: "study_explain_back_attempts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    study_lesson_id = table.Column<Guid>(type: "uuid", nullable: false),
                    prompt_id = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    explanation = table.Column<string>(type: "text", nullable: false),
                    checked_key_points = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb"),
                    checked_count = table.Column<int>(type: "integer", nullable: false),
                    key_point_count = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_study_explain_back_attempts", x => x.id);
                    table.CheckConstraint("ck_study_explain_back_attempts_counts", "key_point_count BETWEEN 2 AND 5 AND checked_count >= 0 AND checked_count <= key_point_count");
                    table.CheckConstraint("ck_study_explain_back_attempts_explanation", "char_length(explanation) BETWEEN 1 AND 2000");
                    table.ForeignKey(
                        name: "fk_study_explain_back_attempts_study_lessons_study_lesson_id",
                        column: x => x.study_lesson_id,
                        principalTable: "study_lessons",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_study_explain_back_attempts_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_review_completions_source",
                table: "review_completions",
                sql: "source IN ('learning_plan','quiz_miss','drill','prep_bank','glossary','explain_back')");

            migrationBuilder.CreateIndex(
                name: "ix_study_explain_back_attempts_lesson_prompt_created_at",
                table: "study_explain_back_attempts",
                columns: new[] { "study_lesson_id", "prompt_id", "created_at", "id" },
                descending: new[] { false, false, true, true });

            migrationBuilder.CreateIndex(
                name: "ix_study_explain_back_attempts_user_id",
                table: "study_explain_back_attempts",
                column: "user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM review_completions WHERE source = 'explain_back';");

            migrationBuilder.DropTable(
                name: "study_explain_back_attempts");

            migrationBuilder.DropCheckConstraint(
                name: "ck_review_completions_source",
                table: "review_completions");

            migrationBuilder.AddCheckConstraint(
                name: "ck_review_completions_source",
                table: "review_completions",
                sql: "source IN ('learning_plan','quiz_miss','drill','prep_bank','glossary')");
        }
    }
}
