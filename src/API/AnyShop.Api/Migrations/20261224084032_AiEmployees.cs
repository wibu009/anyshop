using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class AiEmployees : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at",
                table: "designer_accounts",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<bool>(
                name: "is_paused",
                table: "designer_accounts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "name",
                table: "designer_accounts",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "style",
                table: "designer_accounts",
                type: "character varying(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "designer_id",
                table: "design_wishes",
                type: "uuid",
                nullable: true);

            // The only designer so far becomes the first employee, with its key and with what it did today.
            migrationBuilder.Sql("""
                UPDATE designer_accounts SET name = 'AI designer', created_at = changed_at;
                UPDATE design_wishes SET designer_id = (SELECT id FROM designer_accounts LIMIT 1) WHERE built_in_at IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "created_at",
                table: "designer_accounts");

            migrationBuilder.DropColumn(
                name: "is_paused",
                table: "designer_accounts");

            migrationBuilder.DropColumn(
                name: "name",
                table: "designer_accounts");

            migrationBuilder.DropColumn(
                name: "style",
                table: "designer_accounts");

            migrationBuilder.DropColumn(
                name: "designer_id",
                table: "design_wishes");
        }
    }
}
