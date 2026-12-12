using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Documents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "document_analysis_cache",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    text_hash = table.Column<string>(type: "char(64)", nullable: false),
                    parser_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    prompt_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    model_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    analysis = table.Column<string>(type: "jsonb", nullable: false),
                    edited = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_document_analysis_cache", x => x.id);
                    table.CheckConstraint("ck_document_analysis_cache_kind", "kind IN ('job_description','resume')");
                });

            migrationBuilder.CreateTable(
                name: "job_descriptions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    title_is_user_set = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    company = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "active"),
                    latest_version_number = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_job_descriptions", x => x.id);
                    table.CheckConstraint("ck_job_descriptions_status", "status IN ('active','archived')");
                });

            migrationBuilder.CreateTable(
                name: "resumes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "active"),
                    latest_version_number = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_resumes", x => x.id);
                    table.CheckConstraint("ck_resumes_status", "status IN ('active','archived')");
                });

            migrationBuilder.CreateTable(
                name: "job_description_versions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    job_description_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    raw_text = table.Column<string>(type: "text", nullable: false),
                    analysis = table.Column<string>(type: "jsonb", nullable: true),
                    analysis_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    analysis_edited = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    text_hash = table.Column<string>(type: "char(64)", nullable: true),
                    parser_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    prompt_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    model_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_job_description_versions", x => x.id);
                    table.CheckConstraint("ck_job_description_versions_analysis_status", "analysis_status IN ('pending','completed','failed','consent_required')");
                    table.ForeignKey(
                        name: "fk_job_description_versions_job_descriptions_job_description_id",
                        column: x => x.job_description_id,
                        principalTable: "job_descriptions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "resume_versions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    resume_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    r2_object_key = table.Column<string>(type: "text", nullable: false),
                    original_file_name = table.Column<string>(type: "text", nullable: false),
                    content_type = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    file_size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    file_hash = table.Column<string>(type: "char(64)", nullable: false),
                    extracted_text = table.Column<string>(type: "text", nullable: true),
                    extraction_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    extraction_error = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    upload_id = table.Column<Guid>(type: "uuid", nullable: true),
                    analysis = table.Column<string>(type: "jsonb", nullable: true),
                    analysis_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    analysis_edited = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    text_hash = table.Column<string>(type: "char(64)", nullable: true),
                    parser_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    prompt_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    model_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_resume_versions", x => x.id);
                    table.CheckConstraint("ck_resume_versions_analysis_status", "analysis_status IN ('pending','completed','failed','consent_required')");
                    table.CheckConstraint("ck_resume_versions_extraction_status", "extraction_status IN ('completed','failed')");
                    table.CheckConstraint("ck_resume_versions_file_size_bytes", "file_size_bytes > 0");
                    table.ForeignKey(
                        name: "fk_resume_versions_resumes_resume_id",
                        column: x => x.resume_id,
                        principalTable: "resumes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ux_document_analysis_cache_key",
                table: "document_analysis_cache",
                columns: new[] { "kind", "text_hash", "parser_version", "prompt_version", "model_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_job_description_versions_job_description_id_version_number",
                table: "job_description_versions",
                columns: new[] { "job_description_id", "version_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_resume_versions_r2_object_key",
                table: "resume_versions",
                column: "r2_object_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_resume_versions_resume_id_version_number",
                table: "resume_versions",
                columns: new[] { "resume_id", "version_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_resume_versions_upload_id",
                table: "resume_versions",
                column: "upload_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "document_analysis_cache");

            migrationBuilder.DropTable(
                name: "job_description_versions");

            migrationBuilder.DropTable(
                name: "resume_versions");

            migrationBuilder.DropTable(
                name: "job_descriptions");

            migrationBuilder.DropTable(
                name: "resumes");
        }
    }
}
