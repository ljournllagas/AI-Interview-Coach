using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAnswerCoachAttempts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "answer_coach_attempts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    profile_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    source_item_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    profile_version = table.Column<int>(type: "integer", nullable: false),
                    target_level = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    judged_level = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    answer = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    evaluation = table.Column<string>(type: "jsonb", nullable: false),
                    weighted_score = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: true),
                    model_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    prompt_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    evaluated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_answer_coach_attempts", x => x.id);
                    table.CheckConstraint("ck_answer_coach_attempts_judged_level", "judged_level IN ('junior','mid','senior','architect')");
                    table.CheckConstraint("ck_answer_coach_attempts_source", "source IN ('prep_bank','interview_drill')");
                    table.CheckConstraint("ck_answer_coach_attempts_target_level", "target_level IN ('junior','mid','senior','architect','ai_assessed')");
                    table.ForeignKey(
                        name: "fk_answer_coach_attempts_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_answer_coach_attempts_user_id",
                table: "answer_coach_attempts",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_answer_coach_attempts_user_item_evaluated_at",
                table: "answer_coach_attempts",
                columns: new[] { "user_id", "source", "profile_key", "source_item_id", "evaluated_at" },
                descending: new[] { false, false, false, false, true });

            // The existing latest rows become first tries. They get no weighted score: SQL does not repeat the C# rule.
            migrationBuilder.Sql(
                """
                INSERT INTO answer_coach_attempts
                    (user_id, source, profile_key, source_item_id, profile_version, target_level, judged_level,
                     answer, evaluation, model_id, prompt_version, evaluated_at)
                SELECT user_id, source, profile_key, source_item_id, profile_version, target_level, judged_level,
                       answer, evaluation, model_id, prompt_version, evaluated_at
                FROM answer_coach_evaluations;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "answer_coach_attempts");
        }
    }
}
