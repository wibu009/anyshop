using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class Extras : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "extras",
                table: "product_types",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "line_notes",
                table: "orders",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "options",
                table: "order_lines",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500);

            migrationBuilder.AddColumn<string>(
                name: "extras",
                table: "order_lines",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "extras",
                table: "product_types");

            migrationBuilder.DropColumn(
                name: "line_notes",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "extras",
                table: "order_lines");

            // Extras made it longer than the old column can be.
            migrationBuilder.Sql("ALTER TABLE order_lines ALTER COLUMN options TYPE character varying(500) USING left(options, 500);");
        }
    }
}
