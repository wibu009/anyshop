using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class Locations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "address",
                table: "locations",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "closed_at",
                table: "locations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "seeded_as",
                table: "locations",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "stock_transfers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_id = table.Column<Guid>(type: "uuid", nullable: false),
                    to_id = table.Column<Guid>(type: "uuid", nullable: false),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    came_back = table.Column<bool>(type: "boolean", nullable: false),
                    closed_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                    closed_by_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    closed_by_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    sent_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sent_by_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    sent_by_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_transfers", x => x.id);
                    table.ForeignKey(
                        name: "fk_stock_transfers_locations_from_id",
                        column: x => x.from_id,
                        principalTable: "locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stock_transfers_locations_to_id",
                        column: x => x.to_id,
                        principalTable: "locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_transfer_lines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_transfer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    variant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_id = table.Column<Guid>(type: "uuid", nullable: true),
                    quantity = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    arrived = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_transfer_lines", x => x.id);
                    table.ForeignKey(
                        name: "fk_stock_transfer_lines_stock_transfers_stock_transfer_id",
                        column: x => x.stock_transfer_id,
                        principalTable: "stock_transfers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stock_transfer_lines_stock_units_unit_id",
                        column: x => x.unit_id,
                        principalTable: "stock_units",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_stock_transfer_lines_stock_transfer_id",
                table: "stock_transfer_lines",
                column: "stock_transfer_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_transfer_lines_unit_id",
                table: "stock_transfer_lines",
                column: "unit_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_transfers_closed_at",
                table: "stock_transfers",
                column: "closed_at",
                filter: "closed_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_stock_transfers_from_id",
                table: "stock_transfers",
                column: "from_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_transfers_sent_at",
                table: "stock_transfers",
                column: "sent_at");

            migrationBuilder.CreateIndex(
                name: "ix_stock_transfers_to_id",
                table: "stock_transfers",
                column: "to_id");

            // Goods between two locations have a place of their own, so the ledger always adds up.
            migrationBuilder.Sql("""
                UPDATE locations SET seeded_as = name;
                INSERT INTO locations (id, name, sells_online) VALUES ('00000000-0000-0000-0000-000000000001', 'On the way (between two locations)', false) ON CONFLICT (id) DO NOTHING;
                ALTER TABLE stock_transfer_lines ADD CONSTRAINT fk_stock_transfer_lines_variant_id FOREIGN KEY (variant_id) REFERENCES variants (id);
                CREATE TRIGGER no_delete BEFORE DELETE OR TRUNCATE ON stock_transfers FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "stock_transfer_lines");

            migrationBuilder.DropTable(
                name: "stock_transfers");

            // This only works as long as no goods were ever sent. The ledger is never deleted.
            migrationBuilder.Sql("DELETE FROM locations WHERE id = '00000000-0000-0000-0000-000000000001';");

            migrationBuilder.DropColumn(
                name: "address",
                table: "locations");

            migrationBuilder.DropColumn(
                name: "closed_at",
                table: "locations");

            migrationBuilder.DropColumn(
                name: "seeded_as",
                table: "locations");
        }
    }
}
