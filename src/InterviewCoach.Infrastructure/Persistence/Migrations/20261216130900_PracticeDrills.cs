using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PracticeDrills : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "practice_drills",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    source_interview_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_turn_id = table.Column<Guid>(type: "uuid", nullable: false),
                    career_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    career_profile_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    question = table.Column<string>(type: "text", nullable: false),
                    competency_key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    question_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    target_level = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    judged_level = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "ready"),
                    answer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    answer = table.Column<string>(type: "text", nullable: true),
                    answered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    evaluation = table.Column<string>(type: "jsonb", nullable: true),
                    model_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    prompt_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    evaluated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_practice_drills", x => x.id);
                    table.CheckConstraint("ck_practice_drills_judged_level", "judged_level IN ('junior','mid','senior','architect')");
                    table.CheckConstraint("ck_practice_drills_status", "status IN ('ready','answered','evaluated')");
                    table.CheckConstraint("ck_practice_drills_target_level", "target_level IN ('junior','mid','senior','architect','ai_assessed')");
                    table.ForeignKey(
                        name: "fk_practice_drills_career_profile_versions_career_profile_vers",
                        columns: x => new { x.career_profile_version_id, x.career_profile_id },
                        principalTable: "career_profile_versions",
                        principalColumns: new[] { "id", "career_profile_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_practice_drills_interview_turns_source_turn_id",
                        column: x => x.source_turn_id,
                        principalTable: "interview_turns",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_practice_drills_interviews_source_interview_id",
                        column: x => x.source_interview_id,
                        principalTable: "interviews",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_practice_drills_career_profile_version_id_career_profile_id",
                table: "practice_drills",
                columns: new[] { "career_profile_version_id", "career_profile_id" });

            migrationBuilder.CreateIndex(
                name: "ix_practice_drills_source_interview_id",
                table: "practice_drills",
                column: "source_interview_id");

            migrationBuilder.CreateIndex(
                name: "ix_practice_drills_source_turn_id",
                table: "practice_drills",
                column: "source_turn_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "practice_drills");
        }
    }
}
