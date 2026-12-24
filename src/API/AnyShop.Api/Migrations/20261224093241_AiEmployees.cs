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
                name: "chosen_id",
                table: "design_wishes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "designer_id",
                table: "design_wishes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "done_by",
                table: "design_wishes",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "tokens",
                table: "design_wishes",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<int>(
                name: "written",
                table: "design_wishes",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "design_wish_steps",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    wish_id = table.Column<Guid>(type: "uuid", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    text = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    begun_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_design_wish_steps", x => x.id);
                    table.ForeignKey(
                        name: "fk_design_wish_steps_design_wishes_wish_id",
                        column: x => x.wish_id,
                        principalTable: "design_wishes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_design_wish_steps_begun_by_at",
                table: "design_wish_steps",
                columns: new[] { "begun_by", "at" },
                filter: "begun_by IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_design_wish_steps_wish_id_at",
                table: "design_wish_steps",
                columns: new[] { "wish_id", "at" });

            // The only designer so far becomes the first of several, with its key and with what it did today.
            migrationBuilder.Sql("""
                UPDATE designer_accounts SET name = 'AI designer', created_at = changed_at;
                UPDATE design_wishes SET designer_id = (SELECT id FROM designer_accounts LIMIT 1), done_by = 'AI designer' WHERE built_in_at IS NOT NULL;
                INSERT INTO design_wish_steps (id, wish_id, at, text, begun_by)
                    SELECT gen_random_uuid(), id, built_in_at, 'AI designer began', designer_id FROM design_wishes WHERE built_in_at IS NOT NULL;
                """);

            migrationBuilder.DropColumn(
                name: "built_in_at",
                table: "design_wishes");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "design_wish_steps");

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
                name: "chosen_id",
                table: "design_wishes");

            migrationBuilder.DropColumn(
                name: "designer_id",
                table: "design_wishes");

            migrationBuilder.DropColumn(
                name: "done_by",
                table: "design_wishes");

            migrationBuilder.DropColumn(
                name: "tokens",
                table: "design_wishes");

            migrationBuilder.DropColumn(
                name: "written",
                table: "design_wishes");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "built_in_at",
                table: "design_wishes",
                type: "timestamp with time zone",
                nullable: true);
        }
    }
}
