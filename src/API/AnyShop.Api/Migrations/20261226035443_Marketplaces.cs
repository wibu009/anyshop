using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class Marketplaces : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "delivery_settlement_refunds",
                columns: table => new
                {
                    refund_id = table.Column<Guid>(type: "uuid", nullable: false),
                    settlement_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_delivery_settlement_refunds", x => x.refund_id);
                    table.ForeignKey(
                        name: "fk_delivery_settlement_refunds_delivery_settlements_settlement",
                        column: x => x.settlement_id,
                        principalTable: "delivery_settlements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_delivery_settlement_refunds_refund_refund_id",
                        column: x => x.refund_id,
                        principalTable: "refunds",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "marketplace_shops",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    environment = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    app_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    service_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    app_secret = table.Column<string>(type: "text", nullable: false),
                    tokens = table.Column<string>(type: "text", nullable: true),
                    shop_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    renewed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    tokens_end_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    keep_back = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    orders_known_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    orders_since = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    listings_read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    list_began_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    list_page = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    busy_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_contact_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    problem = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    needs_consent = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    removed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_marketplace_shops", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "marketplace_listings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    shop_id = table.Column<Guid>(type: "uuid", nullable: false),
                    item_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    model_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    sku = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    variant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_chosen = table.Column<bool>(type: "boolean", nullable: false),
                    sent_stock = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: true),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    problem = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    is_gone = table.Column<bool>(type: "boolean", nullable: false),
                    is_over = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_marketplace_listings", x => x.id);
                    table.ForeignKey(
                        name: "fk_marketplace_listings_marketplace_shops_shop_id",
                        column: x => x.shop_id,
                        principalTable: "marketplace_shops",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "marketplace_orders",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    shop_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    problem = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    is_stuck = table.Column<bool>(type: "boolean", nullable: false),
                    tried_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    pieces = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_marketplace_orders", x => x.id);
                    table.ForeignKey(
                        name: "fk_marketplace_orders_marketplace_shops_shop_id",
                        column: x => x.shop_id,
                        principalTable: "marketplace_shops",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_delivery_settlement_refunds_settlement_id",
                table: "delivery_settlement_refunds",
                column: "settlement_id");

            migrationBuilder.CreateIndex(
                name: "ix_marketplace_listings_shop_id_item_id_model_id",
                table: "marketplace_listings",
                columns: new[] { "shop_id", "item_id", "model_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_marketplace_listings_variant_id",
                table: "marketplace_listings",
                column: "variant_id");

            migrationBuilder.CreateIndex(
                name: "ix_marketplace_orders_shop_id_number",
                table: "marketplace_orders",
                columns: new[] { "shop_id", "number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_marketplace_orders_to_help",
                table: "marketplace_orders",
                column: "shop_id",
                filter: "problem IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_marketplace_shops_provider",
                table: "marketplace_shops",
                column: "provider",
                unique: true,
                filter: "removed_at IS NULL");

            migrationBuilder.Sql("ALTER TABLE marketplace_listings ADD CONSTRAINT fk_marketplace_listings_variant_id FOREIGN KEY (variant_id) REFERENCES variants (id);");
            migrationBuilder.Sql("CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON delivery_settlement_refunds FOR EACH STATEMENT EXECUTE FUNCTION reject_change();");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "delivery_settlement_refunds");

            migrationBuilder.DropTable(
                name: "marketplace_listings");

            migrationBuilder.DropTable(
                name: "marketplace_orders");

            migrationBuilder.DropTable(
                name: "marketplace_shops");
        }
    }
}
