using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class OnlineOrders : Migration
    {
        private static readonly (string Table, string Column, string Target)[] CrossModuleLinks =
        [
            ("stock_reservations", "order_id", "orders"), ("stock_reservations", "variant_id", "variants"), ("refund_requests", "order_id", "orders"),
        ];

        private static readonly string[] AppendOnlyTables = ["delivery_settlements", "delivery_settlement_payments"];
        private static readonly string[] NeverDeletedTables = ["stock_reservations", "refund_requests", "order_contacts", "shipments"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "reserved",
                table: "stock_levels",
                type: "numeric(28,4)",
                precision: 28,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "payout_account_number",
                table: "shop_security",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "payout_bank_code",
                table: "shop_security",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "payout_bank_name",
                table: "shop_security",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "payout_holder",
                table: "shop_security",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "description",
                table: "products",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid[]>(
                name: "image_ids",
                table: "products",
                type: "uuid[]",
                nullable: false,
                defaultValue: new Guid[0]);

            migrationBuilder.AddColumn<bool>(
                name: "is_online",
                table: "products",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "reference",
                table: "payments",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "cancel_reason",
                table: "orders",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "cancelled_at",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "delivery",
                table: "orders",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "delivery_fee",
                table: "orders",
                type: "numeric(28,4)",
                precision: 28,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "is_on_the_way",
                table: "orders",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "pay_before",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "payment_choice",
                table: "orders",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "return_days",
                table: "orders",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "tracking_hash",
                table: "orders",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "sells_online",
                table: "locations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "delivery_settlements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    expected = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    received = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_delivery_settlements", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "order_contacts",
                columns: table => new
                {
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    phone_key = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: false),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    removed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_order_contacts", x => x.order_id);
                    table.ForeignKey(
                        name: "fk_order_contacts_order_order_id",
                        column: x => x.order_id,
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "refund_requests",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    destination = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    decided_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                    decided_by_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    decided_by_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    requested_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_by_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    requested_by_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_refund_requests", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "shipments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    carrier = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    tracking_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    failure_reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shipments", x => x.id);
                    table.ForeignKey(
                        name: "fk_shipments_order_order_id",
                        column: x => x.order_id,
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_reservations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    variant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_id = table.Column<Guid>(type: "uuid", nullable: true),
                    quantity = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_reservations", x => x.id);
                    table.ForeignKey(
                        name: "fk_stock_reservations_locations_location_id",
                        column: x => x.location_id,
                        principalTable: "locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stock_reservations_stock_unit_unit_id",
                        column: x => x.unit_id,
                        principalTable: "stock_units",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "delivery_settlement_payments",
                columns: table => new
                {
                    payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    settlement_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_delivery_settlement_payments", x => x.payment_id);
                    table.ForeignKey(
                        name: "fk_delivery_settlement_payments_delivery_settlements_settlemen",
                        column: x => x.settlement_id,
                        principalTable: "delivery_settlements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_delivery_settlement_payments_payment_payment_id",
                        column: x => x.payment_id,
                        principalTable: "payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_orders_pay_before",
                table: "orders",
                column: "pay_before",
                filter: "pay_before IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_orders_tracking_hash",
                table: "orders",
                column: "tracking_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_locations_sells_online",
                table: "locations",
                column: "sells_online",
                unique: true,
                filter: "sells_online");

            migrationBuilder.CreateIndex(
                name: "ix_delivery_settlement_payments_settlement_id",
                table: "delivery_settlement_payments",
                column: "settlement_id");

            migrationBuilder.CreateIndex(
                name: "ix_order_contacts_phone_key",
                table: "order_contacts",
                column: "phone_key");

            migrationBuilder.CreateIndex(
                name: "ix_refund_requests_order_id",
                table: "refund_requests",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "ix_shipments_order_id",
                table: "shipments",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_reservations_location_id",
                table: "stock_reservations",
                column: "location_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_reservations_order_id",
                table: "stock_reservations",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_reservations_unit_id",
                table: "stock_reservations",
                column: "unit_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_reservations_variant_id",
                table: "stock_reservations",
                column: "variant_id",
                filter: "closed_at IS NULL");

            foreach (var (table, column, target) in CrossModuleLinks)
            {
                migrationBuilder.Sql(
                    $"ALTER TABLE {table} ADD CONSTRAINT fk_{table}_{column} FOREIGN KEY ({column}) REFERENCES {target} (id);");
            }

            foreach (var table in AppendOnlyTables)
            {
                migrationBuilder.Sql(
                    $"CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON {table} FOR EACH STATEMENT EXECUTE FUNCTION reject_change();");
            }

            foreach (var table in NeverDeletedTables)
            {
                migrationBuilder.Sql(
                    $"CREATE TRIGGER no_delete BEFORE DELETE OR TRUNCATE ON {table} FOR EACH STATEMENT EXECUTE FUNCTION reject_change();");
            }

            // Products that exist already appear in the web shop once the owner turns it on.
            migrationBuilder.Sql("ALTER TABLE products ALTER COLUMN is_online DROP DEFAULT, ALTER COLUMN description DROP DEFAULT, ALTER COLUMN image_ids DROP DEFAULT;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "delivery_settlement_payments");

            migrationBuilder.DropTable(
                name: "order_contacts");

            migrationBuilder.DropTable(
                name: "refund_requests");

            migrationBuilder.DropTable(
                name: "shipments");

            migrationBuilder.DropTable(
                name: "stock_reservations");

            migrationBuilder.DropTable(
                name: "delivery_settlements");

            migrationBuilder.DropIndex(
                name: "ix_orders_pay_before",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_tracking_hash",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_locations_sells_online",
                table: "locations");

            migrationBuilder.DropColumn(
                name: "reserved",
                table: "stock_levels");

            migrationBuilder.DropColumn(
                name: "payout_account_number",
                table: "shop_security");

            migrationBuilder.DropColumn(
                name: "payout_bank_code",
                table: "shop_security");

            migrationBuilder.DropColumn(
                name: "payout_bank_name",
                table: "shop_security");

            migrationBuilder.DropColumn(
                name: "payout_holder",
                table: "shop_security");

            migrationBuilder.DropColumn(
                name: "description",
                table: "products");

            migrationBuilder.DropColumn(
                name: "image_ids",
                table: "products");

            migrationBuilder.DropColumn(
                name: "is_online",
                table: "products");

            migrationBuilder.DropColumn(
                name: "reference",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "cancel_reason",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "cancelled_at",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "delivery",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "delivery_fee",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "is_on_the_way",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "pay_before",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "payment_choice",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "return_days",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "tracking_hash",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "sells_online",
                table: "locations");
        }
    }
}
