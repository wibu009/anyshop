using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class Reports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "handed_over_at",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            // Orders from before: a delivery says when it arrived. Everything else was handed over when the goods left the stock.
            migrationBuilder.Sql(
                """
                UPDATE orders o SET handed_over_at = coalesce(
                    (SELECT max(s.closed_at) FROM shipments s WHERE s.order_id = o.id AND s.status = 'Delivered'),
                    (SELECT min(m.created_at) FROM stock_movements m WHERE m.source_id = o.id AND m.reason = 'Sale'),
                    o.created_at)
                WHERE o.fulfillment_status = 'Fulfilled' AND NOT o.is_on_the_way;
                """);

            migrationBuilder.CreateIndex(
                name: "ix_orders_handed_over_at",
                table: "orders",
                column: "handed_over_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_orders_handed_over_at",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "handed_over_at",
                table: "orders");
        }
    }
}
