using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kaizen.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Starts the history of the <c>auth</c> schema, which <c>database/setup-roles.sql</c> creates.
    /// The running API may read this history, to compare versions, and never change it.
    /// </summary>
    public partial class CreateAuthSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "REVOKE INSERT, UPDATE, DELETE ON auth.__ef_migrations_history FROM kaizen_auth_runtime;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "GRANT INSERT, UPDATE, DELETE ON auth.__ef_migrations_history TO kaizen_auth_runtime;");
        }
    }
}
