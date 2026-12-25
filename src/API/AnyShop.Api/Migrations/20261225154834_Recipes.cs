using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class Recipes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_ingredient",
                table: "product_types",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ingredients",
                table: "order_lines",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.CreateTable(
                name: "recipe_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    variant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    product_type_id = table.Column<Guid>(type: "uuid", nullable: true),
                    extra_id = table.Column<string>(type: "character varying(101)", maxLength: 101, nullable: true),
                    ingredient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_recipe_items", x => x.id);
                    table.CheckConstraint("ck_recipe_items_owner", "(variant_id IS NOT NULL AND product_type_id IS NULL AND extra_id IS NULL) OR (variant_id IS NULL AND product_type_id IS NOT NULL AND extra_id IS NOT NULL)");
                    table.ForeignKey(
                        name: "fk_recipe_items_product_types_product_type_id",
                        column: x => x.product_type_id,
                        principalTable: "product_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_recipe_items_variants_ingredient_id",
                        column: x => x.ingredient_id,
                        principalTable: "variants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_recipe_items_variants_variant_id",
                        column: x => x.variant_id,
                        principalTable: "variants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_recipe_items_ingredient_id",
                table: "recipe_items",
                column: "ingredient_id");

            migrationBuilder.CreateIndex(
                name: "ix_recipe_items_product_type_id",
                table: "recipe_items",
                column: "product_type_id");

            migrationBuilder.CreateIndex(
                name: "ix_recipe_items_variant_id",
                table: "recipe_items",
                column: "variant_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "recipe_items");

            migrationBuilder.DropColumn(
                name: "is_ingredient",
                table: "product_types");

            migrationBuilder.DropColumn(
                name: "ingredients",
                table: "order_lines");
        }
    }
}
