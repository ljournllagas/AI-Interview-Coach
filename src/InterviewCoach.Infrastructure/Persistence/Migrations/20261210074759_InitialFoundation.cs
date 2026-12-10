using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ai_usage_ledger",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    operation_id = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    task_alias = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    provider = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false, defaultValue: "google_gemini"),
                    model_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    input_tokens = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    output_tokens = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    input_audio_seconds = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false, defaultValue: 0m),
                    output_audio_seconds = table.Column<decimal>(type: "numeric(14,3)", precision: 14, scale: 3, nullable: false, defaultValue: 0m),
                    thinking_tokens = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    estimated_cost_usd = table.Column<decimal>(type: "numeric(14,8)", precision: 14, scale: 8, nullable: false, defaultValue: 0m),
                    actual_cost_usd = table.Column<decimal>(type: "numeric(14,8)", precision: 14, scale: 8, nullable: true),
                    fx_php_per_usd = table.Column<decimal>(type: "numeric(10,4)", precision: 10, scale: 4, nullable: false),
                    estimated_cost_php = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false, defaultValue: 0m),
                    actual_cost_php = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: true),
                    reservation_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    rate_card_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    usage_metadata = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{}'::jsonb"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    reconciled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ai_usage_ledger", x => x.id);
                    table.CheckConstraint("ck_ai_usage_ledger_reservation_status", "reservation_status IN ('reserved','reconciled','released','failed')");
                });

            migrationBuilder.CreateTable(
                name: "app_settings",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    theme_preference = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: "system"),
                    ai_consent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ai_consent_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    ai_consent_withdrawn_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_app_settings", x => x.id);
                    table.CheckConstraint("ck_app_settings_singleton", "id = 1");
                    table.CheckConstraint("ck_app_settings_theme", "theme_preference IN ('light','dark','system')");
                });

            migrationBuilder.CreateTable(
                name: "audit_events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    event_type = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    subject_type = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    subject_id = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    metadata = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{}'::jsonb"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_events", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "data_protection_keys",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    friendly_name = table.Column<string>(type: "text", nullable: true),
                    xml = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_data_protection_keys", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "developer_profile",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    display_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    current_role = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    years_experience = table.Column<decimal>(type: "numeric(4,1)", precision: 4, scale: 1, nullable: true),
                    default_career_profile_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    default_target_level = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_developer_profile", x => x.id);
                    table.CheckConstraint("ck_developer_profile_singleton", "id = 1");
                    table.CheckConstraint("ck_developer_profile_target_level", "default_target_level IN ('junior','mid','senior','architect','ai_assessed')");
                });

            migrationBuilder.InsertData(
                table: "app_settings",
                columns: new[] { "id", "ai_consent_at", "ai_consent_version", "ai_consent_withdrawn_at", "theme_preference", "updated_at" },
                values: new object[] { (short)1, null, null, null, "system", new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

            migrationBuilder.InsertData(
                table: "developer_profile",
                columns: new[] { "id", "current_role", "default_career_profile_key", "default_target_level", "display_name", "updated_at", "years_experience" },
                values: new object[] { (short)1, null, null, null, null, new DateTimeOffset(new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null });

            migrationBuilder.CreateIndex(
                name: "ix_ai_usage_ledger_operation_id",
                table: "ai_usage_ledger",
                column: "operation_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_ai_usage_period",
                table: "ai_usage_ledger",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_audit_events_created",
                table: "audit_events",
                column: "created_at",
                descending: new bool[0]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ai_usage_ledger");

            migrationBuilder.DropTable(
                name: "app_settings");

            migrationBuilder.DropTable(
                name: "audit_events");

            migrationBuilder.DropTable(
                name: "data_protection_keys");

            migrationBuilder.DropTable(
                name: "developer_profile");
        }
    }
}
