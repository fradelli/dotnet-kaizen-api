using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kaizen.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGoogleSignInAndOwner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "subject",
                schema: "auth",
                table: "auth_challenge",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "owner_grant",
                schema: "auth",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    email = table.Column<string>(type: "text", nullable: true),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_owner_grant", x => x.id);
                    table.ForeignKey(
                        name: "fk_owner_grant_account_account_id",
                        column: x => x.account_id,
                        principalSchema: "auth",
                        principalTable: "account",
                        principalColumn: "id");
                });

            migrationBuilder.CreateIndex(
                name: "ix_owner_grant_account_id",
                schema: "auth",
                table: "owner_grant",
                column: "account_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "owner_grant",
                schema: "auth");

            migrationBuilder.DropColumn(
                name: "subject",
                schema: "auth",
                table: "auth_challenge");
        }
    }
}
