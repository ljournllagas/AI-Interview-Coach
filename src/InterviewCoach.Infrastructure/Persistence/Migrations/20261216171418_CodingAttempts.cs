using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CodingAttempts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "coding_attempts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    challenge_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    language = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    career_profile_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    code = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    passed_tests = table.Column<int>(type: "integer", nullable: false),
                    total_tests = table.Column<int>(type: "integer", nullable: false),
                    result = table.Column<string>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_coding_attempts", x => x.id);
                    table.CheckConstraint("ck_coding_attempts_counts", "passed_tests >= 0 AND total_tests >= 0 AND passed_tests <= total_tests");
                    table.CheckConstraint("ck_coding_attempts_language", "language IN ('csharp','python')");
                    table.CheckConstraint("ck_coding_attempts_status", "status IN ('passed','failed','compile_error','runtime_error','timeout')");
                });

            migrationBuilder.CreateIndex(
                name: "ix_coding_attempts_challenge_profile_created_at",
                table: "coding_attempts",
                columns: new[] { "career_profile_key", "challenge_key", "created_at", "id" },
                descending: new[] { false, false, true, true });

            migrationBuilder.CreateIndex(
                name: "ix_coding_attempts_profile_created_at",
                table: "coding_attempts",
                columns: new[] { "career_profile_key", "created_at", "id" },
                descending: new[] { false, true, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "coding_attempts");
        }
    }
}
