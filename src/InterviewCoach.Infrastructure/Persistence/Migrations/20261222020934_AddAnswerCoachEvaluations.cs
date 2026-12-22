using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAnswerCoachEvaluations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "answer_coach_evaluations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    profile_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    profile_version = table.Column<int>(type: "integer", nullable: false),
                    source_item_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    competency_key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    competency_display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    question = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    target_level = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    judged_level = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    answer = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    answer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    evaluation = table.Column<string>(type: "jsonb", nullable: false),
                    model_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    prompt_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    evaluated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_answer_coach_evaluations", x => x.id);
                    table.CheckConstraint("ck_answer_coach_evaluations_judged_level", "judged_level IN ('junior','mid','senior','architect')");
                    table.CheckConstraint("ck_answer_coach_evaluations_source", "source IN ('prep_bank','interview_drill')");
                    table.CheckConstraint("ck_answer_coach_evaluations_target_level", "target_level IN ('junior','mid','senior','architect','ai_assessed')");
                    table.ForeignKey(
                        name: "fk_answer_coach_evaluations_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_answer_coach_evaluations_user_id",
                table: "answer_coach_evaluations",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ux_answer_coach_evaluations_user_source_profile_item",
                table: "answer_coach_evaluations",
                columns: new[] { "user_id", "source", "profile_key", "source_item_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "answer_coach_evaluations");
        }
    }
}
