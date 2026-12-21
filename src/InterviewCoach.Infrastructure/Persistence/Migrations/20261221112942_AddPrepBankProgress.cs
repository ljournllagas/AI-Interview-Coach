using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPrepBankProgress : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_review_completions_source",
                table: "review_completions");

            migrationBuilder.CreateTable(
                name: "prep_bank_progress",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    profile_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    profile_version = table.Column<int>(type: "integer", nullable: false),
                    question_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    competency_key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    rating = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    answer_draft = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    saved = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    rated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_prep_bank_progress", x => x.id);
                    table.CheckConstraint("ck_prep_bank_progress_rating", "rating IS NULL OR rating IN ('needs-practice','got-it')");
                    table.CheckConstraint("ck_prep_bank_progress_rating_timestamp", "(rating IS NULL AND rated_at IS NULL) OR (rating IS NOT NULL AND rated_at IS NOT NULL)");
                    table.ForeignKey(
                        name: "fk_prep_bank_progress_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_review_completions_source",
                table: "review_completions",
                sql: "source IN ('learning_plan','quiz_miss','drill','prep_bank')");

            migrationBuilder.CreateIndex(
                name: "ix_prep_bank_progress_user_id",
                table: "prep_bank_progress",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ux_prep_bank_progress_user_profile_question",
                table: "prep_bank_progress",
                columns: new[] { "user_id", "profile_key", "question_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM review_completions WHERE source = 'prep_bank';");

            migrationBuilder.DropTable(
                name: "prep_bank_progress");

            migrationBuilder.DropCheckConstraint(
                name: "ck_review_completions_source",
                table: "review_completions");

            migrationBuilder.AddCheckConstraint(
                name: "ck_review_completions_source",
                table: "review_completions",
                sql: "source IN ('learning_plan','quiz_miss','drill')");
        }
    }
}
