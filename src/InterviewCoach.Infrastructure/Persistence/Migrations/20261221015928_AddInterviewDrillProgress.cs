using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddInterviewDrillProgress : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "interview_drill_progress",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    profile_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    drill_id = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    competency_key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    rating = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_interview_drill_progress", x => x.id);
                    table.CheckConstraint("ck_interview_drill_progress_rating", "rating IN ('needs-practice','solid','strong')");
                    table.ForeignKey(
                        name: "fk_interview_drill_progress_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_interview_drill_progress_user_id",
                table: "interview_drill_progress",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ux_interview_drill_progress_user_profile_drill",
                table: "interview_drill_progress",
                columns: new[] { "user_id", "profile_key", "drill_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "interview_drill_progress");
        }
    }
}
