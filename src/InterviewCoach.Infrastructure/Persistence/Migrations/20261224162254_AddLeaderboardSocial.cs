using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLeaderboardSocial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_score_events_source",
                table: "score_events");

            migrationBuilder.CreateTable(
                name: "leaderboard_blocks",
                columns: table => new
                {
                    blocker_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    blocked_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_leaderboard_blocks", x => new { x.blocker_user_id, x.blocked_user_id });
                    table.ForeignKey(
                        name: "fk_leaderboard_blocks_users_blocked_user_id",
                        column: x => x.blocked_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_leaderboard_blocks_users_blocker_user_id",
                        column: x => x.blocker_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "leaderboard_follows",
                columns: table => new
                {
                    follower_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    followed_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_leaderboard_follows", x => new { x.follower_user_id, x.followed_user_id });
                    table.ForeignKey(
                        name: "fk_leaderboard_follows_users_followed_user_id",
                        column: x => x.followed_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_leaderboard_follows_users_follower_user_id",
                        column: x => x.follower_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "leaderboard_kudos",
                columns: table => new
                {
                    giver_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    receiver_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    career_profile_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    week_start = table.Column<DateOnly>(type: "date", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_leaderboard_kudos", x => new { x.giver_user_id, x.receiver_user_id, x.career_profile_key, x.week_start });
                    table.ForeignKey(
                        name: "fk_leaderboard_kudos_users_giver_user_id",
                        column: x => x.giver_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_leaderboard_kudos_users_receiver_user_id",
                        column: x => x.receiver_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "rival_challenges",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    sender_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    receiver_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    career_profile_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    challenge_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    resolved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_rival_challenges", x => x.id);
                    table.CheckConstraint("ck_rival_challenges_status", "status IN ('open','completed','declined','expired')");
                    table.ForeignKey(
                        name: "fk_rival_challenges_users_receiver_user_id",
                        column: x => x.receiver_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_rival_challenges_users_sender_user_id",
                        column: x => x.sender_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_score_events_source",
                table: "score_events",
                sql: "source IN ('coding_pass','interview_report','rival_bonus')");

            migrationBuilder.CreateIndex(
                name: "ix_leaderboard_blocks_blocked_user_id",
                table: "leaderboard_blocks",
                column: "blocked_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_leaderboard_blocks_blocker_user_id",
                table: "leaderboard_blocks",
                column: "blocker_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_leaderboard_follows_followed_user_id",
                table: "leaderboard_follows",
                column: "followed_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_leaderboard_follows_follower_user_id",
                table: "leaderboard_follows",
                column: "follower_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_leaderboard_kudos_giver_user_id",
                table: "leaderboard_kudos",
                column: "giver_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_leaderboard_kudos_giver_user_id_created_at",
                table: "leaderboard_kudos",
                columns: new[] { "giver_user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_leaderboard_kudos_receiver_user_id_career_profile_key_week_",
                table: "leaderboard_kudos",
                columns: new[] { "receiver_user_id", "career_profile_key", "week_start" });

            migrationBuilder.CreateIndex(
                name: "ix_rival_challenges_receiver_user_id_status",
                table: "rival_challenges",
                columns: new[] { "receiver_user_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_rival_challenges_sender_user_id",
                table: "rival_challenges",
                column: "sender_user_id");

            migrationBuilder.CreateIndex(
                name: "ux_rival_challenges_once",
                table: "rival_challenges",
                columns: new[] { "sender_user_id", "receiver_user_id", "challenge_key" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "leaderboard_blocks");

            migrationBuilder.DropTable(
                name: "leaderboard_follows");

            migrationBuilder.DropTable(
                name: "leaderboard_kudos");

            migrationBuilder.DropTable(
                name: "rival_challenges");

            migrationBuilder.DropCheckConstraint(
                name: "ck_score_events_source",
                table: "score_events");

            // The old check rejects these rows, so a rollback must remove the bonus points.
            migrationBuilder.Sql("DELETE FROM score_events WHERE source = 'rival_bonus';");

            migrationBuilder.AddCheckConstraint(
                name: "ck_score_events_source",
                table: "score_events",
                sql: "source IN ('coding_pass','interview_report')");
        }
    }
}
