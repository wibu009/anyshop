using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class CountAndRegisterRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_stock_counts_location_id",
                table: "stock_counts");

            migrationBuilder.DropIndex(
                name: "ix_cash_shifts_open_register",
                table: "cash_shifts");

            migrationBuilder.AddColumn<long>(
                name: "counted_after_movement_id",
                table: "stock_count_lines",
                type: "bigint",
                nullable: true);

            // Earlier counts did not remember when each product was counted, so open ones start again with empty fields.
            // Only the newest one stays open, because a location now has one at a time. No stock changes here.
            migrationBuilder.Sql(
                """
                UPDATE stock_count_lines l SET counted = NULL, counted_serials = NULL
                FROM stock_counts c WHERE c.id = l.stock_count_id AND c.status = 'Open';
                UPDATE stock_counts c SET status = 'Cancelled', finished_at = now()
                WHERE c.status = 'Open' AND EXISTS (
                    SELECT 1 FROM stock_counts n WHERE n.location_id = c.location_id AND n.status = 'Open' AND (n.started_at, n.id) > (c.started_at, c.id));
                """);

            migrationBuilder.CreateIndex(
                name: "ix_stock_counts_open_location",
                table: "stock_counts",
                column: "location_id",
                unique: true,
                filter: "status = 'Open'");

            // The EF model cannot describe an index on an expression. "Main" and "main" are the same drawer.
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX ix_cash_shifts_open_register ON cash_shifts (location_id, lower(register)) WHERE closed_at IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX ix_cash_shifts_open_register;");

            migrationBuilder.DropIndex(
                name: "ix_stock_counts_open_location",
                table: "stock_counts");

            migrationBuilder.DropColumn(
                name: "counted_after_movement_id",
                table: "stock_count_lines");

            migrationBuilder.CreateIndex(
                name: "ix_stock_counts_location_id",
                table: "stock_counts",
                column: "location_id");

            migrationBuilder.CreateIndex(
                name: "ix_cash_shifts_open_register",
                table: "cash_shifts",
                columns: new[] { "location_id", "register" },
                unique: true,
                filter: "closed_at IS NULL");
        }
    }
}
