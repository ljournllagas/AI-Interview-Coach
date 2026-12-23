using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWeakEvidenceReviewSources : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_review_completions_source",
                table: "review_completions");

            migrationBuilder.AddCheckConstraint(
                name: "ck_review_completions_source",
                table: "review_completions",
                sql: "source IN ('learning_plan','quiz_miss','drill','prep_bank','glossary','explain_back','coding_attempt','practice_drill')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM review_completions WHERE source IN ('coding_attempt','practice_drill');");

            migrationBuilder.DropCheckConstraint(
                name: "ck_review_completions_source",
                table: "review_completions");

            migrationBuilder.AddCheckConstraint(
                name: "ck_review_completions_source",
                table: "review_completions",
                sql: "source IN ('learning_plan','quiz_miss','drill','prep_bank','glossary','explain_back')");
        }
    }
}
