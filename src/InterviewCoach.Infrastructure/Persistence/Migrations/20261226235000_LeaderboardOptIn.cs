using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LeaderboardOptIn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<bool>(
                name: "visible",
                table: "leaderboard_members",
                type: "boolean",
                nullable: false,
                defaultValue: false,
                oldClrType: typeof(bool),
                oldType: "boolean",
                oldDefaultValue: true);

            // The switch was on before the member chose, so each listed member chooses again (D-166).
            // A member who turned it off made a choice and keeps it. Names, points and social rows stay.
            migrationBuilder.Sql("""
                UPDATE leaderboard_members
                SET visible = FALSE, notice_seen_at = NULL, updated_at = now()
                WHERE visible;

                UPDATE rival_challenges
                SET status = 'expired', resolved_at = now()
                WHERE status = 'open';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The earlier choices are not stored, so the members stay hidden.
            migrationBuilder.AlterColumn<bool>(
                name: "visible",
                table: "leaderboard_members",
                type: "boolean",
                nullable: false,
                defaultValue: true,
                oldClrType: typeof(bool),
                oldType: "boolean",
                oldDefaultValue: false);
        }
    }
}
