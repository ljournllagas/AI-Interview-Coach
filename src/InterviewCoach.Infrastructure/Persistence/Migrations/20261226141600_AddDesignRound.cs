using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDesignRound : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "format",
                table: "interviews",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "standard");

            migrationBuilder.AddColumn<string>(
                name: "answer_board",
                table: "interview_turns",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "design_stage",
                table: "interview_turns",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_interviews_format",
                table: "interviews",
                sql: "format IN ('standard','design_round')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_interviews_format",
                table: "interviews");

            migrationBuilder.DropColumn(
                name: "format",
                table: "interviews");

            migrationBuilder.DropColumn(
                name: "answer_board",
                table: "interview_turns");

            migrationBuilder.DropColumn(
                name: "design_stage",
                table: "interview_turns");
        }
    }
}
