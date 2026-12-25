using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class Preorders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "parts",
                table: "tab_lines",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<DateOnly>(
                name: "expected_on",
                table: "products",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "preorder_most",
                table: "products",
                type: "numeric(28,4)",
                precision: 28,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "deposit",
                table: "orders",
                type: "numeric(28,4)",
                precision: 28,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "is_deposit_paid",
                table: "orders",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "waits_for",
                table: "orders",
                type: "date",
                nullable: true);

            // Nobody knows the cost of goods that are not there yet. It is written before they leave the stock, and nothing else ever changes.
            migrationBuilder.Sql(
                """
                DROP TRIGGER append_only ON order_lines;
                CREATE TRIGGER append_only BEFORE DELETE OR TRUNCATE ON order_lines FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                CREATE FUNCTION allow_late_cost() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF to_jsonb(NEW) - 'unit_cost' = to_jsonb(OLD) - 'unit_cost'
                        AND EXISTS (SELECT 1 FROM orders WHERE id = OLD.order_id AND waits_for IS NOT NULL AND status = 'Confirmed')
                        AND NOT EXISTS (SELECT 1 FROM stock_movements WHERE source_id = OLD.order_id) THEN
                        RETURN NEW;
                    END IF;
                    RAISE EXCEPTION '% on % is not allowed: add a new record instead', TG_OP, TG_TABLE_NAME;
                END $$;
                CREATE TRIGGER only_late_cost BEFORE UPDATE ON order_lines FOR EACH ROW EXECUTE FUNCTION allow_late_cost();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP TRIGGER only_late_cost ON order_lines;
                DROP FUNCTION allow_late_cost();
                DROP TRIGGER append_only ON order_lines;
                CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON order_lines FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                """);

            migrationBuilder.DropColumn(
                name: "parts",
                table: "tab_lines");

            migrationBuilder.DropColumn(
                name: "expected_on",
                table: "products");

            migrationBuilder.DropColumn(
                name: "preorder_most",
                table: "products");

            migrationBuilder.DropColumn(
                name: "deposit",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "is_deposit_paid",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "waits_for",
                table: "orders");
        }
    }
}
