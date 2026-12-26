using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddScoreChecksAndContentReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "content_reports",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    content_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    content_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    reason = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_content_reports", x => x.id);
                    table.CheckConstraint("ck_content_reports_content_type", "content_type IN ('prep_bank', 'interview_drill', 'coding_challenge', 'glossary_term')");
                    table.CheckConstraint("ck_content_reports_reason", "reason IN ('wrong', 'unclear', 'out_of_date', 'broken_link')");
                    table.ForeignKey(
                        name: "fk_content_reports_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "score_checks",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    interview_id = table.Column<Guid>(type: "uuid", nullable: false),
                    turn_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reason = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    first_scores = table.Column<string>(type: "jsonb", nullable: false),
                    second_scores = table.Column<string>(type: "jsonb", nullable: false),
                    first_model_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    first_prompt_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    first_overall = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: true),
                    second_overall = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: true),
                    agreement = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    model_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    prompt_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_score_checks", x => x.id);
                    table.CheckConstraint("ck_score_checks_agreement", "agreement IN ('agree', 'differ', 'not_comparable')");
                    table.CheckConstraint("ck_score_checks_reason", "reason IN ('too_low', 'too_high', 'not_what_i_said', 'other')");
                    table.ForeignKey(
                        name: "fk_score_checks_interview_turns_turn_id",
                        column: x => x.turn_id,
                        principalTable: "interview_turns",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_score_checks_interviews_interview_id",
                        column: x => x.interview_id,
                        principalTable: "interviews",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_score_checks_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_content_reports_user_id",
                table: "content_reports",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_content_reports_user_id_content_type_content_id",
                table: "content_reports",
                columns: new[] { "user_id", "content_type", "content_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_score_checks_interview_id",
                table: "score_checks",
                column: "interview_id");

            migrationBuilder.CreateIndex(
                name: "ix_score_checks_turn_id",
                table: "score_checks",
                column: "turn_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_score_checks_user_id",
                table: "score_checks",
                column: "user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "content_reports");

            migrationBuilder.DropTable(
                name: "score_checks");
        }
    }
}
