using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class Repairs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "warranty_months",
                table: "product_types",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "warranty_months",
                table: "order_lines",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "repairs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    phone_key = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    item = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    serial = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    order_line_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_under_warranty = table.Column<bool>(type: "boolean", nullable: false),
                    fault = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    accessories = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    estimate = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: true),
                    promised_on = table.Column<DateOnly>(type: "date", nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    tracking_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    sale_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    removed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_repairs", x => x.id);
                    table.ForeignKey(
                        name: "fk_repairs_customers_customer_id",
                        column: x => x.customer_id,
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_repairs_order_lines_order_line_id",
                        column: x => x.order_line_id,
                        principalTable: "order_lines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_repairs_orders_sale_id",
                        column: x => x.sale_id,
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "repair_parts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    repair_id = table.Column<Guid>(type: "uuid", nullable: false),
                    write_off_id = table.Column<Guid>(type: "uuid", nullable: false),
                    variant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    serial = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    quantity = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_repair_parts", x => x.id);
                    table.ForeignKey(
                        name: "fk_repair_parts_repairs_repair_id",
                        column: x => x.repair_id,
                        principalTable: "repairs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "repair_steps",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    repair_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    estimate = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: true),
                    promised_on = table.Column<DateOnly>(type: "date", nullable: true),
                    is_under_warranty = table.Column<bool>(type: "boolean", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_repair_steps", x => x.id);
                    table.ForeignKey(
                        name: "fk_repair_steps_repairs_repair_id",
                        column: x => x.repair_id,
                        principalTable: "repairs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_order_lines_serial",
                table: "order_lines",
                column: "serial",
                filter: "serial IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_order_lines_warranty_months",
                table: "order_lines",
                column: "warranty_months",
                filter: "warranty_months > 0");

            migrationBuilder.CreateIndex(
                name: "ix_repair_parts_repair_id",
                table: "repair_parts",
                column: "repair_id");

            migrationBuilder.CreateIndex(
                name: "ix_repair_steps_repair_id",
                table: "repair_steps",
                column: "repair_id");

            migrationBuilder.CreateIndex(
                name: "ix_repairs_created_at",
                table: "repairs",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_repairs_customer_id",
                table: "repairs",
                column: "customer_id");

            migrationBuilder.CreateIndex(
                name: "ix_repairs_number",
                table: "repairs",
                column: "number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_repairs_open",
                table: "repairs",
                column: "location_id",
                filter: "closed_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_repairs_order_line_id",
                table: "repairs",
                column: "order_line_id");

            migrationBuilder.CreateIndex(
                name: "ix_repairs_phone_key",
                table: "repairs",
                column: "phone_key");

            migrationBuilder.CreateIndex(
                name: "ix_repairs_sale_id",
                table: "repairs",
                column: "sale_id");

            migrationBuilder.CreateIndex(
                name: "ix_repairs_tracking_hash",
                table: "repairs",
                column: "tracking_hash",
                unique: true);

            // Links to other modules, and records that nobody deletes. The notes of a step go away when a customer wants to be forgotten.
            migrationBuilder.Sql(
                """
                ALTER TABLE repairs ADD CONSTRAINT fk_repairs_location_id FOREIGN KEY (location_id) REFERENCES locations (id);
                ALTER TABLE repair_parts ADD CONSTRAINT fk_repair_parts_variant_id FOREIGN KEY (variant_id) REFERENCES variants (id);
                ALTER TABLE repair_parts ADD CONSTRAINT fk_repair_parts_write_off_id FOREIGN KEY (write_off_id) REFERENCES stock_write_offs (id);
                CREATE TRIGGER no_delete BEFORE DELETE OR TRUNCATE ON repairs FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                CREATE TRIGGER no_delete BEFORE DELETE OR TRUNCATE ON repair_steps FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON repair_parts FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "repair_parts");

            migrationBuilder.DropTable(
                name: "repair_steps");

            migrationBuilder.DropTable(
                name: "repairs");

            migrationBuilder.DropIndex(
                name: "ix_order_lines_serial",
                table: "order_lines");

            migrationBuilder.DropIndex(
                name: "ix_order_lines_warranty_months",
                table: "order_lines");

            migrationBuilder.DropColumn(
                name: "warranty_months",
                table: "product_types");

            migrationBuilder.DropColumn(
                name: "warranty_months",
                table: "order_lines");
        }
    }
}
