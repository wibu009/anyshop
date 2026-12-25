using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class Coupons : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "code",
                table: "order_rules",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_order_rules_code",
                table: "order_rules",
                column: "code",
                filter: "code IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_order_rules_code",
                table: "order_rules");

            migrationBuilder.DropColumn(
                name: "code",
                table: "order_rules");
        }
    }
}
