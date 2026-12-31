using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CodingCertificates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "certificates",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    career_profile_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    target_level = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    holder_name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    code = table.Column<string>(type: "character varying(19)", maxLength: 19, nullable: false),
                    facts = table.Column<string>(type: "jsonb", nullable: false),
                    rules_version = table.Column<int>(type: "integer", nullable: false),
                    issued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_certificates", x => x.id);
                    table.CheckConstraint("ck_certificates_kind", "kind IN ('coding_track', 'practice_interview')");
                    table.CheckConstraint("ck_certificates_target_level", "(kind = 'practice_interview') = (target_level IS NOT NULL)");
                    table.ForeignKey(
                        name: "fk_certificates_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_certificates_user_id",
                table: "certificates",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ux_certificates_code",
                table: "certificates",
                column: "code",
                unique: true);

            // One certificate per track. coalesce, because two NULL levels are not equal to PostgreSQL.
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX ux_certificates_user_kind_profile_level " +
                "ON certificates (user_id, kind, career_profile_key, coalesce(target_level, ''));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "certificates");
        }
    }
}
