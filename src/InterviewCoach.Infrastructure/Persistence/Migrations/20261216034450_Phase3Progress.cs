using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase3Progress : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "learning_recommendations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    career_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    competency_key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    skill_id = table.Column<Guid>(type: "uuid", nullable: true),
                    dedupe_key = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    activity = table.Column<string>(type: "text", nullable: false),
                    rationale = table.Column<string>(type: "text", nullable: false),
                    recurrence_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "active"),
                    source_interview_id = table.Column<Guid>(type: "uuid", nullable: true),
                    last_source_interview_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_learning_recommendations", x => x.id);
                    table.CheckConstraint("ck_learning_recommendations_recurrence_count", "recurrence_count >= 1");
                    table.CheckConstraint("ck_learning_recommendations_status", "status IN ('active','completed')");
                    table.ForeignKey(
                        name: "fk_learning_recommendations_career_profiles_career_profile_id",
                        column: x => x.career_profile_id,
                        principalTable: "career_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_learning_recommendations_interviews_last_source_interview_id",
                        column: x => x.last_source_interview_id,
                        principalTable: "interviews",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_learning_recommendations_interviews_source_interview_id",
                        column: x => x.source_interview_id,
                        principalTable: "interviews",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_learning_recommendations_skill_catalog_skill_id",
                        column: x => x.skill_id,
                        principalTable: "skill_catalog",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "skill_assessments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    interview_id = table.Column<Guid>(type: "uuid", nullable: true),
                    turn_id = table.Column<Guid>(type: "uuid", nullable: true),
                    career_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    skill_id = table.Column<Guid>(type: "uuid", nullable: false),
                    competency_key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    source = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    proficiency = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    confidence = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    evidence = table.Column<string>(type: "text", nullable: true),
                    explanation = table.Column<string>(type: "text", nullable: true),
                    assessed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_skill_assessments", x => x.id);
                    table.CheckConstraint("ck_skill_assessments_confidence", "confidence IS NULL OR confidence IN ('low','medium','high')");
                    table.CheckConstraint("ck_skill_assessments_proficiency", "proficiency IN ('beginner','basic','intermediate','advanced','expert')");
                    table.CheckConstraint("ck_skill_assessments_shape", "(source = 'ai' AND interview_id IS NOT NULL AND turn_id IS NOT NULL AND competency_key IS NOT NULL AND confidence IS NOT NULL AND evidence IS NOT NULL AND explanation IS NULL) OR (source = 'manual' AND explanation IS NOT NULL AND interview_id IS NULL AND turn_id IS NULL AND competency_key IS NULL AND confidence IS NULL AND evidence IS NULL)");
                    table.CheckConstraint("ck_skill_assessments_source", "source IN ('ai','manual')");
                    table.ForeignKey(
                        name: "fk_skill_assessments_career_profiles_career_profile_id",
                        column: x => x.career_profile_id,
                        principalTable: "career_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_skill_assessments_interview_turns_turn_id",
                        column: x => x.turn_id,
                        principalTable: "interview_turns",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_skill_assessments_interviews_interview_id",
                        column: x => x.interview_id,
                        principalTable: "interviews",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_skill_assessments_skill_catalog_skill_id",
                        column: x => x.skill_id,
                        principalTable: "skill_catalog",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "learning_recommendation_sources",
                columns: table => new
                {
                    recommendation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    interview_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_learning_recommendation_sources", x => new { x.recommendation_id, x.interview_id });
                    table.ForeignKey(
                        name: "fk_learning_recommendation_sources_interviews_interview_id",
                        column: x => x.interview_id,
                        principalTable: "interviews",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_learning_recommendation_sources_learning_recommendations_re",
                        column: x => x.recommendation_id,
                        principalTable: "learning_recommendations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_learning_recommendation_sources_interview_id",
                table: "learning_recommendation_sources",
                column: "interview_id");

            migrationBuilder.CreateIndex(
                name: "ix_learning_recommendations_last_source_interview_id",
                table: "learning_recommendations",
                column: "last_source_interview_id");

            migrationBuilder.CreateIndex(
                name: "ix_learning_recommendations_profile_status",
                table: "learning_recommendations",
                columns: new[] { "career_profile_id", "status", "recurrence_count", "updated_at" },
                descending: new[] { false, false, true, true });

            migrationBuilder.CreateIndex(
                name: "ix_learning_recommendations_skill_id",
                table: "learning_recommendations",
                column: "skill_id");

            migrationBuilder.CreateIndex(
                name: "ix_learning_recommendations_source_interview_id",
                table: "learning_recommendations",
                column: "source_interview_id");

            migrationBuilder.CreateIndex(
                name: "ux_learning_recommendations_profile_dedupe",
                table: "learning_recommendations",
                columns: new[] { "career_profile_id", "dedupe_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_skill_assessments_interview_id",
                table: "skill_assessments",
                column: "interview_id");

            migrationBuilder.CreateIndex(
                name: "ix_skill_assessments_profile_skill_assessed",
                table: "skill_assessments",
                columns: new[] { "career_profile_id", "skill_id", "assessed_at" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "ix_skill_assessments_skill_id",
                table: "skill_assessments",
                column: "skill_id");

            migrationBuilder.CreateIndex(
                name: "ux_skill_assessments_turn_skill",
                table: "skill_assessments",
                columns: new[] { "turn_id", "skill_id" },
                unique: true,
                filter: "turn_id IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "learning_recommendation_sources");

            migrationBuilder.DropTable(
                name: "skill_assessments");

            migrationBuilder.DropTable(
                name: "learning_recommendations");
        }
    }
}
