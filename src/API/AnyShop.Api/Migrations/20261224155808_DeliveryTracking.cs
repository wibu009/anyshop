using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class DeliveryTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "courier_id",
                table: "shipments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "arrive_from",
                table: "orders",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "arrive_until",
                table: "orders",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "latitude",
                table: "order_contacts",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "longitude",
                table: "order_contacts",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "latitude",
                table: "locations",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "longitude",
                table: "locations",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "cash_shift_id",
                table: "delivery_settlements",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "carrier_links",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    secret = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_message_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_carrier_links", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "delivery_steps",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    place = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_delivery_steps", x => x.id);
                    table.ForeignKey(
                        name: "fk_delivery_steps_order_order_id",
                        column: x => x.order_id,
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_shipments_courier_id",
                table: "shipments",
                column: "courier_id");

            migrationBuilder.CreateIndex(
                name: "ix_shipments_tracking_code",
                table: "shipments",
                column: "tracking_code");

            migrationBuilder.CreateIndex(
                name: "ix_delivery_settlements_cash_shift_id",
                table: "delivery_settlements",
                column: "cash_shift_id");

            migrationBuilder.CreateIndex(
                name: "ix_carrier_links_name",
                table: "carrier_links",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_delivery_steps_order_id",
                table: "delivery_steps",
                column: "order_id");

            migrationBuilder.AddForeignKey(
                name: "fk_delivery_settlements_cash_shifts_cash_shift_id",
                table: "delivery_settlements",
                column: "cash_shift_id",
                principalTable: "cash_shifts",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                ALTER TABLE shipments ADD CONSTRAINT fk_shipments_courier_id FOREIGN KEY (courier_id) REFERENCES users (id);
                CREATE TRIGGER no_delete BEFORE DELETE OR TRUNCATE ON delivery_steps FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_delivery_settlements_cash_shifts_cash_shift_id",
                table: "delivery_settlements");

            migrationBuilder.DropTable(
                name: "carrier_links");

            migrationBuilder.DropTable(
                name: "delivery_steps");

            migrationBuilder.DropIndex(
                name: "ix_shipments_courier_id",
                table: "shipments");

            migrationBuilder.DropIndex(
                name: "ix_shipments_tracking_code",
                table: "shipments");

            migrationBuilder.DropIndex(
                name: "ix_delivery_settlements_cash_shift_id",
                table: "delivery_settlements");

            migrationBuilder.DropColumn(
                name: "courier_id",
                table: "shipments");

            migrationBuilder.DropColumn(
                name: "arrive_from",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "arrive_until",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "latitude",
                table: "order_contacts");

            migrationBuilder.DropColumn(
                name: "longitude",
                table: "order_contacts");

            migrationBuilder.DropColumn(
                name: "latitude",
                table: "locations");

            migrationBuilder.DropColumn(
                name: "longitude",
                table: "locations");

            migrationBuilder.DropColumn(
                name: "cash_shift_id",
                table: "delivery_settlements");
        }
    }
}
