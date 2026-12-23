using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class OnlineOrderReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_stock_reservations_unit_id",
                table: "stock_reservations");

            migrationBuilder.AddColumn<decimal>(
                name: "to_collect",
                table: "shipments",
                type: "numeric(28,4)",
                precision: 28,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "confirm_before",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "found_tracking_hash",
                table: "orders",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "owed",
                table: "orders",
                type: "numeric(28,4)",
                precision: 28,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "deleted_at",
                table: "media_files",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "transfer_references",
                columns: table => new
                {
                    payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    text = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_transfer_references", x => x.payment_id);
                    table.ForeignKey(
                        name: "fk_transfer_references_payments_payment_id",
                        column: x => x.payment_id,
                        principalTable: "payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            // What the bank wrote can name a customer, so it moves out of the table that nobody can change.
            migrationBuilder.Sql("INSERT INTO transfer_references (payment_id, text) SELECT id, reference FROM payments WHERE reference IS NOT NULL;");
            migrationBuilder.DropColumn(
                name: "reference",
                table: "payments");

            migrationBuilder.CreateIndex(
                name: "ix_stock_reservations_unit_id",
                table: "stock_reservations",
                column: "unit_id",
                unique: true,
                filter: "closed_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_orders_confirm_before",
                table: "orders",
                column: "confirm_before",
                filter: "confirm_before IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_orders_found_tracking_hash",
                table: "orders",
                column: "found_tracking_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_orders_owed",
                table: "orders",
                column: "owed",
                filter: "owed > 0");

            // The owner can delete a picture for good, but nobody can swap it. A refund request keeps its amount, and
            // is decided once.
            migrationBuilder.Sql(
                """
                DROP TRIGGER append_only ON media_contents;
                CREATE TRIGGER no_change BEFORE UPDATE OR TRUNCATE ON media_contents FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                CREATE TRIGGER no_change BEFORE UPDATE ON refund_requests FOR EACH ROW
                    WHEN (OLD.amount <> NEW.amount OR OLD.order_id <> NEW.order_id OR (OLD.status <> 'Waiting' AND OLD.status <> NEW.status))
                    EXECUTE FUNCTION reject_change();
                ALTER TABLE orders ALTER COLUMN owed DROP DEFAULT;
                ALTER TABLE shipments ALTER COLUMN to_collect DROP DEFAULT;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP TRIGGER no_change ON refund_requests;
                DROP TRIGGER no_change ON media_contents;
                CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON media_contents FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                """);

            migrationBuilder.DropTable(
                name: "transfer_references");

            migrationBuilder.DropIndex(
                name: "ix_stock_reservations_unit_id",
                table: "stock_reservations");

            migrationBuilder.DropIndex(
                name: "ix_orders_confirm_before",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_found_tracking_hash",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_owed",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "to_collect",
                table: "shipments");

            migrationBuilder.DropColumn(
                name: "confirm_before",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "found_tracking_hash",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "owed",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "deleted_at",
                table: "media_files");

            migrationBuilder.AddColumn<string>(
                name: "reference",
                table: "payments",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_stock_reservations_unit_id",
                table: "stock_reservations",
                column: "unit_id");
        }
    }
}
