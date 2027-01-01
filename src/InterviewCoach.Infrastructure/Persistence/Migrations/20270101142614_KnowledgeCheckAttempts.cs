using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class KnowledgeCheckAttempts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_certificates_kind",
                table: "certificates");

            migrationBuilder.CreateTable(
                name: "knowledge_check_attempts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    career_profile_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    questions = table.Column<string>(type: "jsonb", nullable: false),
                    answers = table.Column<string>(type: "jsonb", nullable: false),
                    correct_count = table.Column<int>(type: "integer", nullable: true),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_knowledge_check_attempts", x => x.id);
                    table.ForeignKey(
                        name: "fk_knowledge_check_attempts_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_certificates_kind",
                table: "certificates",
                sql: "kind IN ('coding_track', 'practice_interview', 'knowledge_check')");

            migrationBuilder.CreateIndex(
                name: "ix_knowledge_check_attempts_user_id",
                table: "knowledge_check_attempts",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ux_knowledge_check_attempts_open",
                table: "knowledge_check_attempts",
                columns: new[] { "user_id", "career_profile_key" },
                unique: true,
                filter: "submitted_at IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The old check refuses these rows, so they go before it returns.
            migrationBuilder.Sql("DELETE FROM certificates WHERE kind = 'knowledge_check';");

            migrationBuilder.DropTable(
                name: "knowledge_check_attempts");

            migrationBuilder.DropCheckConstraint(
                name: "ck_certificates_kind",
                table: "certificates");

            migrationBuilder.AddCheckConstraint(
                name: "ck_certificates_kind",
                table: "certificates",
                sql: "kind IN ('coding_track', 'practice_interview')");
        }
    }
}
