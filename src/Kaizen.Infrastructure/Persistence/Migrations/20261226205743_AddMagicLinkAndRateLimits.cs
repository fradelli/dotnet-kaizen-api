using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kaizen.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMagicLinkAndRateLimits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "auth_challenge",
                schema: "auth",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    purpose = table.Column<string>(type: "text", nullable: false),
                    email = table.Column<string>(type: "text", nullable: false),
                    token_hash = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_auth_challenge", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "auth_rate_limit",
                schema: "auth",
                columns: table => new
                {
                    operation = table.Column<string>(type: "text", nullable: false),
                    subject_hash = table.Column<string>(type: "text", nullable: false),
                    count = table.Column<int>(type: "integer", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_auth_rate_limit", x => new { x.operation, x.subject_hash });
                });

            migrationBuilder.CreateIndex(
                name: "ix_auth_challenge_email_purpose",
                schema: "auth",
                table: "auth_challenge",
                columns: new[] { "email", "purpose" },
                unique: true,
                filter: "used_at IS NULL AND cancelled_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_auth_challenge_expires_at",
                schema: "auth",
                table: "auth_challenge",
                column: "expires_at");

            migrationBuilder.CreateIndex(
                name: "ix_auth_challenge_token_hash",
                schema: "auth",
                table: "auth_challenge",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_auth_rate_limit_expires_at",
                schema: "auth",
                table: "auth_rate_limit",
                column: "expires_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "auth_challenge",
                schema: "auth");

            migrationBuilder.DropTable(
                name: "auth_rate_limit",
                schema: "auth");
        }
    }
}
