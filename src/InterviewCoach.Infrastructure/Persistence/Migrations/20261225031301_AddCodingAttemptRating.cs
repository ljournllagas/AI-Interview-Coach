using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InterviewCoach.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCodingAttemptRating : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "rated_at",
                table: "coding_attempts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "rating",
                table: "coding_attempts",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_coding_attempts_rating",
                table: "coding_attempts",
                sql: "rating IS NULL OR rating IN ('needs-practice','got-it')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_coding_attempts_rating_timestamp",
                table: "coding_attempts",
                sql: "(rating IS NULL) = (rated_at IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_coding_attempts_rating",
                table: "coding_attempts");

            migrationBuilder.DropCheckConstraint(
                name: "ck_coding_attempts_rating_timestamp",
                table: "coding_attempts");

            migrationBuilder.DropColumn(
                name: "rated_at",
                table: "coding_attempts");

            migrationBuilder.DropColumn(
                name: "rating",
                table: "coding_attempts");
        }
    }
}
