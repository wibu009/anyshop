using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class MakingList : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "made_tickets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    made_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_made_tickets", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_tab_rounds_created_at",
                table: "tab_rounds",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_orders_open_online",
                table: "orders",
                column: "location_id",
                filter: "channel = 'Online' AND status = 'Confirmed' AND fulfillment_status = 'Unfulfilled'");

            migrationBuilder.Sql("ALTER TABLE made_tickets ADD CONSTRAINT fk_made_tickets_location_id FOREIGN KEY (location_id) REFERENCES locations (id);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "made_tickets");

            migrationBuilder.DropIndex(
                name: "ix_tab_rounds_created_at",
                table: "tab_rounds");

            migrationBuilder.DropIndex(
                name: "ix_orders_open_online",
                table: "orders");
        }
    }
}
