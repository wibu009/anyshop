using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class VariantOrder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "position",
                table: "variants",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "fingerprint",
                table: "product_imports",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");
            migrationBuilder.Sql("""
                UPDATE variants v SET position = o.position
                FROM (SELECT id, row_number() OVER (PARTITION BY product_id ORDER BY id) - 1 AS position FROM variants) o
                WHERE o.id = v.id
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "position",
                table: "variants");

            migrationBuilder.DropColumn(
                name: "fingerprint",
                table: "product_imports");
        }
    }
}
