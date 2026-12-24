using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class KeepRemovedCarriers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_carrier_links_name",
                table: "carrier_links");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "removed_at",
                table: "carrier_links",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_carrier_links_name",
                table: "carrier_links",
                column: "name",
                unique: true,
                filter: "removed_at IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The older version deletes a carrier that somebody disconnects.
            migrationBuilder.Sql("DELETE FROM carrier_links WHERE removed_at IS NOT NULL;");

            migrationBuilder.DropIndex(
                name: "ix_carrier_links_name",
                table: "carrier_links");

            migrationBuilder.DropColumn(
                name: "removed_at",
                table: "carrier_links");

            migrationBuilder.CreateIndex(
                name: "ix_carrier_links_name",
                table: "carrier_links",
                column: "name",
                unique: true);
        }
    }
}
