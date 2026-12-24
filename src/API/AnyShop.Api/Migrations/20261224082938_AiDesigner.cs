using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class AiDesigner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "built_in_at",
                table: "design_wishes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "run_id",
                table: "design_wishes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "runs",
                table: "design_wishes",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "is_built_in",
                table: "ai_workers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "designer_accounts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    address = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    key_box = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    most_per_day = table.Column<int>(type: "integer", nullable: false),
                    worker_id = table.Column<Guid>(type: "uuid", nullable: false),
                    changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_designer_accounts", x => x.id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "designer_accounts");

            migrationBuilder.DropColumn(
                name: "built_in_at",
                table: "design_wishes");

            migrationBuilder.DropColumn(
                name: "run_id",
                table: "design_wishes");

            migrationBuilder.DropColumn(
                name: "runs",
                table: "design_wishes");

            migrationBuilder.DropColumn(
                name: "is_built_in",
                table: "ai_workers");
        }
    }
}
