using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EvaluationsReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "answer_evaluations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    interview_id = table.Column<Guid>(type: "uuid", nullable: false),
                    turn_id = table.Column<Guid>(type: "uuid", nullable: false),
                    judged_level = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    rubric_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    scores = table.Column<string>(type: "jsonb", nullable: false, defaultValue: "{}"),
                    directive = table.Column<string>(type: "jsonb", nullable: true),
                    model_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    prompt_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_answer_evaluations", x => x.id);
                    table.ForeignKey(
                        name: "fk_answer_evaluations_interview_turns_turn_id",
                        column: x => x.turn_id,
                        principalTable: "interview_turns",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_answer_evaluations_interviews_interview_id",
                        column: x => x.interview_id,
                        principalTable: "interviews",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "interview_reports",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    interview_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "pending"),
                    report = table.Column<string>(type: "jsonb", nullable: true),
                    coverage_partial = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    assessed_level = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    model_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    prompt_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_interview_reports", x => x.id);
                    table.CheckConstraint("ck_interview_reports_status", "status IN ('pending','completed','failed')");
                    table.ForeignKey(
                        name: "fk_interview_reports_interviews_interview_id",
                        column: x => x.interview_id,
                        principalTable: "interviews",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_answer_evaluations_interview_id",
                table: "answer_evaluations",
                column: "interview_id");

            migrationBuilder.CreateIndex(
                name: "ix_answer_evaluations_turn_id",
                table: "answer_evaluations",
                column: "turn_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_interview_reports_interview_id_version",
                table: "interview_reports",
                columns: new[] { "interview_id", "version" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "answer_evaluations");

            migrationBuilder.DropTable(
                name: "interview_reports");
        }
    }
}
