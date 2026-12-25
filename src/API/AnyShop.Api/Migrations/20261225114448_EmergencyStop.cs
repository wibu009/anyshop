using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class EmergencyStop : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "stopped_at",
                table: "shop_security",
                type: "timestamp with time zone",
                nullable: true);

            // For what one account did. EF cannot describe an index on a part of the actor.
            migrationBuilder.Sql("CREATE INDEX ix_audit_entries_actor_id ON audit_entries (actor_id, id)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX ix_audit_entries_actor_id");
            migrationBuilder.DropColumn(
                name: "stopped_at",
                table: "shop_security");
        }
    }
}
