using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class Carriers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "weight",
                table: "variants",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "carrier_id",
                table: "orders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_booked",
                table: "orders",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "province",
                table: "order_contacts",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ward",
                table: "order_contacts",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "code",
                table: "carrier_links",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "environment",
                table: "carrier_links",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_for_checkout",
                table: "carrier_links",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "pick_up_id",
                table: "carrier_links",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "pick_up_text",
                table: "carrier_links",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "problem",
                table: "carrier_links",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "provider",
                table: "carrier_links",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "carrier_bookings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    carrier_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reference = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    stage = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    tracking_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    to_collect = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    fee = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: true),
                    weight = table.Column<int>(type: "integer", nullable: false),
                    length = table.Column<int>(type: "integer", nullable: false),
                    width = table.Column<int>(type: "integer", nullable: false),
                    height = table.Column<int>(type: "integer", nullable: false),
                    may_open = table.Column<bool>(type: "boolean", nullable: false),
                    note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    problem = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    needs_look = table.Column<bool>(type: "boolean", nullable: false),
                    tried_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    failures = table.Column<int>(type: "integer", nullable: false),
                    arrive_on = table.Column<DateOnly>(type: "date", nullable: true),
                    shipment_id = table.Column<Guid>(type: "uuid", nullable: true),
                    paid_out_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    booked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_carrier_bookings", x => x.id);
                    table.ForeignKey(
                        name: "fk_carrier_bookings_carrier_link_carrier_id",
                        column: x => x.carrier_id,
                        principalTable: "carrier_links",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_carrier_bookings_order_order_id",
                        column: x => x.order_id,
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_carrier_bookings_shipment_shipment_id",
                        column: x => x.shipment_id,
                        principalTable: "shipments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_orders_carrier_id",
                table: "orders",
                column: "carrier_id");

            migrationBuilder.CreateIndex(
                name: "ix_carrier_bookings_carrier_id_tracking_code",
                table: "carrier_bookings",
                columns: new[] { "carrier_id", "tracking_code" });

            migrationBuilder.CreateIndex(
                name: "ix_carrier_bookings_needs_look",
                table: "carrier_bookings",
                column: "order_id",
                unique: true,
                filter: "needs_look");

            migrationBuilder.CreateIndex(
                name: "ix_carrier_bookings_reference",
                table: "carrier_bookings",
                column: "reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_carrier_bookings_shipment_id",
                table: "carrier_bookings",
                column: "shipment_id");

            migrationBuilder.AddForeignKey(
                name: "fk_orders_carrier_links_carrier_id",
                table: "orders",
                column: "carrier_id",
                principalTable: "carrier_links",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                CREATE TRIGGER no_delete BEFORE DELETE OR TRUNCATE ON carrier_bookings FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_orders_carrier_links_carrier_id",
                table: "orders");

            migrationBuilder.DropTable(
                name: "carrier_bookings");

            migrationBuilder.DropIndex(
                name: "ix_orders_carrier_id",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "weight",
                table: "variants");

            migrationBuilder.DropColumn(
                name: "carrier_id",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "is_booked",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "province",
                table: "order_contacts");

            migrationBuilder.DropColumn(
                name: "ward",
                table: "order_contacts");

            migrationBuilder.DropColumn(
                name: "code",
                table: "carrier_links");

            migrationBuilder.DropColumn(
                name: "environment",
                table: "carrier_links");

            migrationBuilder.DropColumn(
                name: "is_for_checkout",
                table: "carrier_links");

            migrationBuilder.DropColumn(
                name: "pick_up_id",
                table: "carrier_links");

            migrationBuilder.DropColumn(
                name: "pick_up_text",
                table: "carrier_links");

            migrationBuilder.DropColumn(
                name: "problem",
                table: "carrier_links");

            migrationBuilder.DropColumn(
                name: "provider",
                table: "carrier_links");
        }
    }
}
