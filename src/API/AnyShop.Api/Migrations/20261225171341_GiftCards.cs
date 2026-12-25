using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class GiftCards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "gift_cards",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    last_four = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_gift_cards", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "gift_card_moves",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    gift_card_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    cash = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    cash_shift_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reference = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_gift_card_moves", x => x.id);
                    table.ForeignKey(
                        name: "fk_gift_card_moves_cash_shifts_cash_shift_id",
                        column: x => x.cash_shift_id,
                        principalTable: "cash_shifts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_gift_card_moves_gift_cards_gift_card_id",
                        column: x => x.gift_card_id,
                        principalTable: "gift_cards",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_gift_card_moves_cash_shift_id",
                table: "gift_card_moves",
                column: "cash_shift_id");

            migrationBuilder.CreateIndex(
                name: "ix_gift_card_moves_created_at",
                table: "gift_card_moves",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_gift_card_moves_gift_card_id",
                table: "gift_card_moves",
                column: "gift_card_id");

            migrationBuilder.CreateIndex(
                name: "ix_gift_card_moves_order_id",
                table: "gift_card_moves",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "ix_gift_cards_code_hash",
                table: "gift_cards",
                column: "code_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_gift_cards_last_four",
                table: "gift_cards",
                column: "last_four");

            migrationBuilder.Sql(
                """
                ALTER TABLE gift_cards ADD CONSTRAINT fk_gift_cards_location_id FOREIGN KEY (location_id) REFERENCES locations (id);
                ALTER TABLE gift_card_moves ADD CONSTRAINT fk_gift_card_moves_order_id FOREIGN KEY (order_id) REFERENCES orders (id);
                CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON gift_card_moves FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                CREATE TRIGGER no_delete BEFORE DELETE OR TRUNCATE ON gift_cards FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "gift_card_moves");

            migrationBuilder.DropTable(
                name: "gift_cards");
        }
    }
}
