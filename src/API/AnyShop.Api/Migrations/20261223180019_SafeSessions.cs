using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class SafeSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_notifications_cancel_token_hash",
                table: "notifications");

            migrationBuilder.AddColumn<int>(
                name: "failed_confirmations",
                table: "users",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string[]>(
                name: "cancel_token_hashes",
                table: "notifications",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            // Links that were already sent keep working.
            migrationBuilder.Sql("UPDATE notifications SET cancel_token_hashes = ARRAY[cancel_token_hash] WHERE cancel_token_hash IS NOT NULL;");

            migrationBuilder.DropColumn(
                name: "cancel_token_hash",
                table: "notifications");

            migrationBuilder.CreateIndex(
                name: "ix_notifications_cancel_token_hashes",
                table: "notifications",
                column: "cancel_token_hashes")
                .Annotation("Npgsql:IndexMethod", "gin");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_notifications_cancel_token_hashes",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "failed_confirmations",
                table: "users");

            migrationBuilder.DropColumn(
                name: "cancel_token_hashes",
                table: "notifications");

            migrationBuilder.AddColumn<string>(
                name: "cancel_token_hash",
                table: "notifications",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_notifications_cancel_token_hash",
                table: "notifications",
                column: "cancel_token_hash");
        }
    }
}
