using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddInterviewRecords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_practice_drills_source",
                table: "practice_drills");

            migrationBuilder.AddColumn<Guid>(
                name: "source_job_interview_question_id",
                table: "practice_drills",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "notes",
                table: "job_interviews",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "recorded_at",
                table: "job_interviews",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "result",
                table: "job_interviews",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "job_interview_questions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    job_interview_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequence = table.Column<int>(type: "integer", nullable: false),
                    question = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    my_answer = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    self_rating = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    competency_key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    question_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_job_interview_questions", x => x.id);
                    table.ForeignKey(
                        name: "fk_job_interview_questions_job_interviews_job_interview_id",
                        column: x => x.job_interview_id,
                        principalTable: "job_interviews",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_job_interview_questions_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_practice_drills_source_job_interview_question_id",
                table: "practice_drills",
                column: "source_job_interview_question_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_practice_drills_source",
                table: "practice_drills",
                sql: "((source_interview_id IS NOT NULL AND source_turn_id IS NOT NULL AND source_prep_brief_id IS NULL AND source_question_index IS NULL AND source_job_interview_question_id IS NULL) OR (source_interview_id IS NULL AND source_turn_id IS NULL AND source_prep_brief_id IS NOT NULL AND source_question_index IS NOT NULL AND source_job_interview_question_id IS NULL) OR (source_job_interview_question_id IS NOT NULL AND source_interview_id IS NULL AND source_turn_id IS NULL AND source_prep_brief_id IS NULL AND source_question_index IS NULL))");

            migrationBuilder.CreateIndex(
                name: "ix_job_interview_questions_job_interview_id_sequence",
                table: "job_interview_questions",
                columns: new[] { "job_interview_id", "sequence" });

            migrationBuilder.CreateIndex(
                name: "ix_job_interview_questions_user_id",
                table: "job_interview_questions",
                column: "user_id");

            migrationBuilder.AddForeignKey(
                name: "fk_practice_drills_job_interview_questions_source_job_intervie",
                table: "practice_drills",
                column: "source_job_interview_question_id",
                principalTable: "job_interview_questions",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // These drills have no other source, so the old constraint cannot hold them.
            migrationBuilder.Sql("DELETE FROM practice_drills WHERE source_job_interview_question_id IS NOT NULL;");

            migrationBuilder.DropForeignKey(
                name: "fk_practice_drills_job_interview_questions_source_job_intervie",
                table: "practice_drills");

            migrationBuilder.DropTable(
                name: "job_interview_questions");

            migrationBuilder.DropIndex(
                name: "ix_practice_drills_source_job_interview_question_id",
                table: "practice_drills");

            migrationBuilder.DropCheckConstraint(
                name: "ck_practice_drills_source",
                table: "practice_drills");

            migrationBuilder.DropColumn(
                name: "source_job_interview_question_id",
                table: "practice_drills");

            migrationBuilder.DropColumn(
                name: "notes",
                table: "job_interviews");

            migrationBuilder.DropColumn(
                name: "recorded_at",
                table: "job_interviews");

            migrationBuilder.DropColumn(
                name: "result",
                table: "job_interviews");

            migrationBuilder.AddCheckConstraint(
                name: "ck_practice_drills_source",
                table: "practice_drills",
                sql: "((source_interview_id IS NOT NULL AND source_turn_id IS NOT NULL AND source_prep_brief_id IS NULL AND source_question_index IS NULL) OR (source_interview_id IS NULL AND source_turn_id IS NULL AND source_prep_brief_id IS NOT NULL AND source_question_index IS NOT NULL))");
        }
    }
}
