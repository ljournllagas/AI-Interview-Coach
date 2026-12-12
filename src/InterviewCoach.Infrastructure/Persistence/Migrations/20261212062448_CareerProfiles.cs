using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CareerProfiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "career_competencies",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    competency_key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    display_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    category = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    description = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_career_competencies", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "career_profiles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    profile_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    display_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    description = table.Column<string>(type: "text", nullable: false),
                    lifecycle_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    current_version_number = table.Column<int>(type: "integer", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_career_profiles", x => x.id);
                    table.CheckConstraint("ck_career_profiles_lifecycle_status", "lifecycle_status IN ('planned','active','retired')");
                });

            migrationBuilder.CreateTable(
                name: "skill_catalog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    skill_key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    display_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    category = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    origin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "active"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_skill_catalog", x => x.id);
                    table.CheckConstraint("ck_skill_catalog_origin", "origin IN ('predefined','ai_discovered','user_added')");
                    table.CheckConstraint("ck_skill_catalog_status", "status IN ('active','merged','archived')");
                });

            migrationBuilder.CreateTable(
                name: "career_profile_versions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    career_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    display_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    description = table.Column<string>(type: "text", nullable: false),
                    question_blueprint = table.Column<string>(type: "jsonb", nullable: false),
                    rubric_definition = table.Column<string>(type: "jsonb", nullable: false),
                    rubric_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    coding_capabilities = table.Column<string>(type: "jsonb", nullable: false),
                    change_notes = table.Column<string>(type: "text", nullable: true),
                    content_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_career_profile_versions", x => x.id);
                    table.CheckConstraint("ck_career_profile_versions_status", "status IN ('published','retired')");
                    table.ForeignKey(
                        name: "fk_career_profile_versions_career_profiles_career_profile_id",
                        column: x => x.career_profile_id,
                        principalTable: "career_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "profile_competencies",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    career_profile_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    competency_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    coverage_weight = table.Column<decimal>(type: "numeric(6,5)", precision: 6, scale: 5, nullable: false),
                    level_expectations = table.Column<string>(type: "jsonb", nullable: false),
                    scenario_seeds = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_profile_competencies", x => x.id);
                    table.CheckConstraint("ck_profile_competencies_coverage_weight", "coverage_weight >= 0 AND coverage_weight <= 1");
                    table.ForeignKey(
                        name: "fk_profile_competencies_career_competencies_competency_id",
                        column: x => x.competency_id,
                        principalTable: "career_competencies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_profile_competencies_career_profile_versions_career_profile",
                        column: x => x.career_profile_version_id,
                        principalTable: "career_profile_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "profile_competency_skills",
                columns: table => new
                {
                    profile_competency_id = table.Column<Guid>(type: "uuid", nullable: false),
                    skill_id = table.Column<Guid>(type: "uuid", nullable: false),
                    relevance_weight = table.Column<decimal>(type: "numeric(6,5)", precision: 6, scale: 5, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_profile_competency_skills", x => new { x.profile_competency_id, x.skill_id });
                    table.CheckConstraint("ck_profile_competency_skills_relevance_weight", "relevance_weight >= 0 AND relevance_weight <= 1");
                    table.ForeignKey(
                        name: "fk_profile_competency_skills_profile_competencies_profile_comp",
                        column: x => x.profile_competency_id,
                        principalTable: "profile_competencies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_profile_competency_skills_skill_catalog_skill_id",
                        column: x => x.skill_id,
                        principalTable: "skill_catalog",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_career_competencies_competency_key",
                table: "career_competencies",
                column: "competency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_career_profile_versions_career_profile_id_version_number",
                table: "career_profile_versions",
                columns: new[] { "career_profile_id", "version_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_career_profile_versions_id_career_profile_id",
                table: "career_profile_versions",
                columns: new[] { "id", "career_profile_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_career_profiles_profile_key",
                table: "career_profiles",
                column: "profile_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_profile_competencies_career_profile_version_id_competency_id",
                table: "profile_competencies",
                columns: new[] { "career_profile_version_id", "competency_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_profile_competencies_career_profile_version_id_sort_order",
                table: "profile_competencies",
                columns: new[] { "career_profile_version_id", "sort_order" });

            migrationBuilder.CreateIndex(
                name: "ix_profile_competencies_competency_id",
                table: "profile_competencies",
                column: "competency_id");

            migrationBuilder.CreateIndex(
                name: "ix_profile_competency_skills_skill_id",
                table: "profile_competency_skills",
                column: "skill_id");

            migrationBuilder.CreateIndex(
                name: "ix_skill_catalog_skill_key",
                table: "skill_catalog",
                column: "skill_key",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "profile_competency_skills");

            migrationBuilder.DropTable(
                name: "profile_competencies");

            migrationBuilder.DropTable(
                name: "skill_catalog");

            migrationBuilder.DropTable(
                name: "career_competencies");

            migrationBuilder.DropTable(
                name: "career_profile_versions");

            migrationBuilder.DropTable(
                name: "career_profiles");
        }
    }
}
