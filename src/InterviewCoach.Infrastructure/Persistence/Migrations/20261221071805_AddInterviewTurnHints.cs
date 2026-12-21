using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddInterviewTurnHints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "interview_turn_hints",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    interview_id = table.Column<Guid>(type: "uuid", nullable: false),
                    turn_id = table.Column<Guid>(type: "uuid", nullable: false),
                    hint_id = table.Column<Guid>(type: "uuid", nullable: false),
                    level = table.Column<short>(type: "smallint", nullable: false),
                    text = table.Column<string>(type: "character varying(1600)", maxLength: 1600, nullable: false),
                    prompt_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    model_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_interview_turn_hints", x => x.id);
                    table.CheckConstraint("ck_interview_turn_hints_level", "level BETWEEN 1 AND 3");
                    table.ForeignKey(
                        name: "fk_interview_turn_hints_interview_turns_turn_id",
                        column: x => x.turn_id,
                        principalTable: "interview_turns",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_interview_turn_hints_interviews_interview_id",
                        column: x => x.interview_id,
                        principalTable: "interviews",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_interview_turn_hints_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_interview_turn_hints_interview_id",
                table: "interview_turn_hints",
                column: "interview_id");

            migrationBuilder.CreateIndex(
                name: "ix_interview_turn_hints_user_id",
                table: "interview_turn_hints",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ux_interview_turn_hints_turn_id_hint_id",
                table: "interview_turn_hints",
                columns: new[] { "turn_id", "hint_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_interview_turn_hints_turn_id_level",
                table: "interview_turn_hints",
                columns: new[] { "turn_id", "level" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "interview_turn_hints");
        }
    }
}
