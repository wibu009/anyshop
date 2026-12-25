using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class Batches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "batch_id",
                table: "stock_movements",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "stock_batches",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    variant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    expires_on = table.Column<DateOnly>(type: "date", nullable: false),
                    on_hand = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_batches", x => x.id);
                    table.ForeignKey(
                        name: "fk_stock_batches_locations_location_id",
                        column: x => x.location_id,
                        principalTable: "locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_stock_movements_batch_id",
                table: "stock_movements",
                column: "batch_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_movements_source_id",
                table: "stock_movements",
                column: "source_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_batches_expires_on",
                table: "stock_batches",
                column: "expires_on",
                filter: "on_hand <> 0");

            migrationBuilder.CreateIndex(
                name: "ix_stock_batches_location_id",
                table: "stock_batches",
                column: "location_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_batches_variant_id_location_id_code_expires_on",
                table: "stock_batches",
                columns: new[] { "variant_id", "location_id", "code", "expires_on" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_stock_movements_stock_batches_batch_id",
                table: "stock_movements",
                column: "batch_id",
                principalTable: "stock_batches",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // A link to a table of another module.
            migrationBuilder.Sql("ALTER TABLE stock_batches ADD CONSTRAINT fk_stock_batches_variant_id FOREIGN KEY (variant_id) REFERENCES variants (id);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_stock_movements_stock_batches_batch_id",
                table: "stock_movements");

            migrationBuilder.DropTable(
                name: "stock_batches");

            migrationBuilder.DropIndex(
                name: "ix_stock_movements_batch_id",
                table: "stock_movements");

            migrationBuilder.DropIndex(
                name: "ix_stock_movements_source_id",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "batch_id",
                table: "stock_movements");
        }
    }
}
