using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddJobInterviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "job_interviews",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    job_description_id = table.Column<Guid>(type: "uuid", nullable: true),
                    career_profile_key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    target_level = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    label = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    round_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    interview_date = table.Column<DateOnly>(type: "date", nullable: false),
                    hours_per_week = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_job_interviews", x => x.id);
                    table.ForeignKey(
                        name: "fk_job_interviews_job_descriptions_job_description_id",
                        column: x => x.job_description_id,
                        principalTable: "job_descriptions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_job_interviews_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_job_interviews_job_description_id",
                table: "job_interviews",
                column: "job_description_id");

            migrationBuilder.CreateIndex(
                name: "ix_job_interviews_user_date",
                table: "job_interviews",
                columns: new[] { "user_id", "interview_date" });

            migrationBuilder.CreateIndex(
                name: "ix_job_interviews_user_id",
                table: "job_interviews",
                column: "user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "job_interviews");
        }
    }
}
