using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PrepBriefPracticeDrills : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "source_turn_id",
                table: "practice_drills",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<Guid>(
                name: "source_interview_id",
                table: "practice_drills",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "source_prep_brief_id",
                table: "practice_drills",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "source_question_index",
                table: "practice_drills",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_practice_drills_source_prep_brief_id",
                table: "practice_drills",
                column: "source_prep_brief_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_practice_drills_source",
                table: "practice_drills",
                sql: "((source_interview_id IS NOT NULL AND source_turn_id IS NOT NULL AND source_prep_brief_id IS NULL AND source_question_index IS NULL) OR (source_interview_id IS NULL AND source_turn_id IS NULL AND source_prep_brief_id IS NOT NULL AND source_question_index IS NOT NULL))");

            migrationBuilder.AddForeignKey(
                name: "fk_practice_drills_prep_briefs_source_prep_brief_id",
                table: "practice_drills",
                column: "source_prep_brief_id",
                principalTable: "prep_briefs",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_practice_drills_prep_briefs_source_prep_brief_id",
                table: "practice_drills");

            migrationBuilder.DropIndex(
                name: "ix_practice_drills_source_prep_brief_id",
                table: "practice_drills");

            migrationBuilder.DropCheckConstraint(
                name: "ck_practice_drills_source",
                table: "practice_drills");

            migrationBuilder.DropColumn(
                name: "source_prep_brief_id",
                table: "practice_drills");

            migrationBuilder.DropColumn(
                name: "source_question_index",
                table: "practice_drills");

            migrationBuilder.AlterColumn<Guid>(
                name: "source_turn_id",
                table: "practice_drills",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "source_interview_id",
                table: "practice_drills",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
