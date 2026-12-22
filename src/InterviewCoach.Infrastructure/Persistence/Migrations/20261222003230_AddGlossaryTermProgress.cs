using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGlossaryTermProgress : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_review_completions_source",
                table: "review_completions");

            migrationBuilder.CreateTable(
                name: "glossary_term_progress",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    term_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    rating = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    rated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    saved = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_glossary_term_progress", x => x.id);
                    table.CheckConstraint("ck_glossary_term_progress_rating", "rating IS NULL OR rating IN ('needs-practice','got-it')");
                    table.CheckConstraint("ck_glossary_term_progress_rating_timestamp", "(rating IS NULL) = (rated_at IS NULL)");
                    table.ForeignKey(
                        name: "fk_glossary_term_progress_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_review_completions_source",
                table: "review_completions",
                sql: "source IN ('learning_plan','quiz_miss','drill','prep_bank','glossary')");

            migrationBuilder.CreateIndex(
                name: "ix_glossary_term_progress_user_id",
                table: "glossary_term_progress",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ux_glossary_term_progress_user_term",
                table: "glossary_term_progress",
                columns: new[] { "user_id", "term_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM review_completions WHERE source = 'glossary';");

            migrationBuilder.DropCheckConstraint(
                name: "ck_review_completions_source",
                table: "review_completions");

            migrationBuilder.AddCheckConstraint(
                name: "ck_review_completions_source",
                table: "review_completions",
                sql: "source IN ('learning_plan','quiz_miss','drill','prep_bank')");

            migrationBuilder.DropTable(
                name: "glossary_term_progress");
        }
    }
}
