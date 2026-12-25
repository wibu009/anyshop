using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class OrderSources : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "source",
                table: "orders",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            // Until now, only customers could place these orders.
            migrationBuilder.Sql("UPDATE orders SET source = 'Web' WHERE channel = 'Online'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "source",
                table: "orders");
        }
    }
}
