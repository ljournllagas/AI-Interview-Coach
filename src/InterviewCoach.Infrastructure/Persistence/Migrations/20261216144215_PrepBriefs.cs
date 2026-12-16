using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PrepBriefs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "prep_briefs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    job_description_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    resume_version_id = table.Column<Guid>(type: "uuid", nullable: true),
                    career_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    input_hash = table.Column<string>(type: "char(64)", fixedLength: true, maxLength: 64, nullable: false),
                    prompt_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    model_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    content = table.Column<string>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_prep_briefs", x => x.id);
                    table.ForeignKey(
                        name: "fk_prep_briefs_career_profiles_career_profile_id",
                        column: x => x.career_profile_id,
                        principalTable: "career_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_prep_briefs_job_description_versions_job_description_versio",
                        column: x => x.job_description_version_id,
                        principalTable: "job_description_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_prep_briefs_resume_versions_resume_version_id",
                        column: x => x.resume_version_id,
                        principalTable: "resume_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_prep_briefs_career_profile_id",
                table: "prep_briefs",
                column: "career_profile_id");

            migrationBuilder.CreateIndex(
                name: "ix_prep_briefs_job_description_version_id",
                table: "prep_briefs",
                column: "job_description_version_id");

            migrationBuilder.CreateIndex(
                name: "ix_prep_briefs_lookup",
                table: "prep_briefs",
                columns: new[] { "job_description_version_id", "career_profile_id", "input_hash" });

            migrationBuilder.CreateIndex(
                name: "ix_prep_briefs_resume_version_id",
                table: "prep_briefs",
                column: "resume_version_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "prep_briefs");
        }
    }
}
