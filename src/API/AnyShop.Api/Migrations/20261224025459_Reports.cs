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

            // Orders from before. At the counter, customers take the goods at once, and an offline sale has the time of the sale.
            // Everything else was handed over when it arrived, or when it left the stock for a customer who picked it up.
            migrationBuilder.Sql(
                """
                UPDATE orders SET handed_over_at = created_at
                WHERE channel = 'Counter' AND fulfillment_status = 'Fulfilled';
                UPDATE orders o SET handed_over_at = coalesce(d.at, s.at, o.created_at)
                FROM orders x
                LEFT JOIN (SELECT order_id, max(closed_at) AS at FROM shipments WHERE status = 'Delivered' GROUP BY order_id) d ON d.order_id = x.id
                LEFT JOIN (SELECT source_id, min(created_at) AS at FROM stock_movements WHERE reason = 'Sale' GROUP BY source_id) s ON s.source_id = x.id
                WHERE o.id = x.id AND o.channel <> 'Counter' AND o.fulfillment_status = 'Fulfilled' AND NOT o.is_on_the_way;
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
