using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VoiceSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "live_model_id",
                table: "interviews",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "voice_next_competency",
                table: "interviews",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "voice_prompt_version",
                table: "interviews",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "voice_summary",
                table: "interviews",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "voice_consent_at",
                table: "app_settings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "voice_consent_version",
                table: "app_settings",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "voice_consent_withdrawn_at",
                table: "app_settings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "interview_transcript_segments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    interview_id = table.Column<Guid>(type: "uuid", nullable: false),
                    segment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    turn_index = table.Column<int>(type: "integer", nullable: false),
                    direction = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    sequence = table.Column<int>(type: "integer", nullable: false),
                    text = table.Column<string>(type: "text", nullable: false),
                    is_final = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_interview_transcript_segments", x => x.id);
                    table.CheckConstraint("ck_interview_transcript_segments_direction", "direction IN ('input','output')");
                    table.CheckConstraint("ck_interview_transcript_segments_sequence", "sequence BETWEEN 1 AND 1000");
                    table.CheckConstraint("ck_interview_transcript_segments_text", "char_length(text) BETWEEN 1 AND 4000");
                    table.CheckConstraint("ck_interview_transcript_segments_turn_index", "turn_index BETWEEN 1 AND 1000");
                    table.ForeignKey(
                        name: "fk_interview_transcript_segments_interviews_interview_id",
                        column: x => x.interview_id,
                        principalTable: "interviews",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "app_settings",
                keyColumn: "id",
                keyValue: (short)1,
                columns: new[] { "voice_consent_at", "voice_consent_version", "voice_consent_withdrawn_at" },
                values: new object[] { null, null, null });

            migrationBuilder.CreateIndex(
                name: "ix_interview_transcript_segments_lookup",
                table: "interview_transcript_segments",
                columns: new[] { "interview_id", "turn_index", "direction", "sequence" });

            migrationBuilder.CreateIndex(
                name: "ux_interview_transcript_segments_interview_segment",
                table: "interview_transcript_segments",
                columns: new[] { "interview_id", "segment_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "interview_transcript_segments");

            migrationBuilder.DropColumn(
                name: "live_model_id",
                table: "interviews");

            migrationBuilder.DropColumn(
                name: "voice_next_competency",
                table: "interviews");

            migrationBuilder.DropColumn(
                name: "voice_prompt_version",
                table: "interviews");

            migrationBuilder.DropColumn(
                name: "voice_summary",
                table: "interviews");

            migrationBuilder.DropColumn(
                name: "voice_consent_at",
                table: "app_settings");

            migrationBuilder.DropColumn(
                name: "voice_consent_version",
                table: "app_settings");

            migrationBuilder.DropColumn(
                name: "voice_consent_withdrawn_at",
                table: "app_settings");
        }
    }
}
