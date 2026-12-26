using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class Prices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "group_id",
                table: "customers",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "customer_groups",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_customer_groups", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "special_prices",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    variant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: true),
                    group_id = table.Column<Guid>(type: "uuid", nullable: true),
                    from_quantity = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    price = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_special_prices", x => x.id);
                    table.CheckConstraint("ck_special_prices_kind", "(location_id IS NOT NULL AND group_id IS NULL AND from_quantity = 0) OR (location_id IS NULL AND (group_id IS NOT NULL OR from_quantity > 0))");
                    table.ForeignKey(
                        name: "fk_special_prices_variant_variant_id",
                        column: x => x.variant_id,
                        principalTable: "variants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_customers_group_id",
                table: "customers",
                column: "group_id");

            migrationBuilder.CreateIndex(
                name: "ix_customer_groups_name",
                table: "customer_groups",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_special_prices_variant_id_location_id_group_id_from_quantity",
                table: "special_prices",
                columns: new[] { "variant_id", "location_id", "group_id", "from_quantity" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.AddForeignKey(
                name: "fk_customers_customer_group_group_id",
                table: "customers",
                column: "group_id",
                principalTable: "customer_groups",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            // Links to other modules. The prices of a group or a location go away with it.
            migrationBuilder.Sql(
                """
                ALTER TABLE special_prices ADD CONSTRAINT fk_special_prices_group_id FOREIGN KEY (group_id) REFERENCES customer_groups (id) ON DELETE CASCADE;
                ALTER TABLE special_prices ADD CONSTRAINT fk_special_prices_location_id FOREIGN KEY (location_id) REFERENCES locations (id) ON DELETE CASCADE;
                CREATE INDEX ix_special_prices_group_id ON special_prices (group_id) WHERE group_id IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_customers_customer_group_group_id",
                table: "customers");

            migrationBuilder.DropTable(
                name: "customer_groups");

            migrationBuilder.DropTable(
                name: "special_prices");

            migrationBuilder.DropIndex(
                name: "ix_customers_group_id",
                table: "customers");

            migrationBuilder.DropColumn(
                name: "group_id",
                table: "customers");
        }
    }
}
