using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class MoneyBetweenAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "paid_from",
                table: "goods_receipts",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "cash_shift_id",
                table: "expenses",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "money_moves",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    day = table.Column<DateOnly>(type: "date", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    fee = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    paid_from = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    supplier_id = table.Column<Guid>(type: "uuid", nullable: true),
                    partner = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    cash_shift_id = table.Column<Guid>(type: "uuid", nullable: true),
                    text = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    document = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    reverses_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_money_moves", x => x.id);
                    table.ForeignKey(
                        name: "fk_money_moves_money_moves_reverses_id",
                        column: x => x.reverses_id,
                        principalTable: "money_moves",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "supplier_returns",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    supplier_id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    credit = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_supplier_returns", x => x.id);
                    table.ForeignKey(
                        name: "fk_supplier_returns_locations_location_id",
                        column: x => x.location_id,
                        principalTable: "locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_supplier_returns_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "supplier_return_lines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    supplier_return_id = table.Column<Guid>(type: "uuid", nullable: false),
                    variant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_id = table.Column<Guid>(type: "uuid", nullable: true),
                    quantity = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    unit_cost = table.Column<decimal>(type: "numeric(28,6)", precision: 28, scale: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_supplier_return_lines", x => x.id);
                    table.ForeignKey(
                        name: "fk_supplier_return_lines_stock_units_unit_id",
                        column: x => x.unit_id,
                        principalTable: "stock_units",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_supplier_return_lines_supplier_returns_supplier_return_id",
                        column: x => x.supplier_return_id,
                        principalTable: "supplier_returns",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_money_moves_day",
                table: "money_moves",
                column: "day");

            migrationBuilder.CreateIndex(
                name: "ix_money_moves_reverses_id",
                table: "money_moves",
                column: "reverses_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_money_moves_supplier_id",
                table: "money_moves",
                column: "supplier_id");

            migrationBuilder.CreateIndex(
                name: "ix_supplier_return_lines_supplier_return_id",
                table: "supplier_return_lines",
                column: "supplier_return_id");

            migrationBuilder.CreateIndex(
                name: "ix_supplier_return_lines_unit_id",
                table: "supplier_return_lines",
                column: "unit_id");

            migrationBuilder.CreateIndex(
                name: "ix_supplier_returns_created_at",
                table: "supplier_returns",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_supplier_returns_location_id",
                table: "supplier_returns",
                column: "location_id");

            migrationBuilder.CreateIndex(
                name: "ix_supplier_returns_supplier_id",
                table: "supplier_returns",
                column: "supplier_id");

            // Links between tables of different modules are not in the model.
            migrationBuilder.Sql("""
                ALTER TABLE money_moves ADD CONSTRAINT fk_money_moves_suppliers FOREIGN KEY (supplier_id) REFERENCES suppliers (id) ON DELETE RESTRICT;
                ALTER TABLE money_moves ADD CONSTRAINT fk_money_moves_cash_shifts FOREIGN KEY (cash_shift_id) REFERENCES cash_shifts (id) ON DELETE RESTRICT;
                ALTER TABLE expenses ADD CONSTRAINT fk_expenses_cash_shifts FOREIGN KEY (cash_shift_id) REFERENCES cash_shifts (id) ON DELETE RESTRICT;
                ALTER TABLE supplier_return_lines ADD CONSTRAINT fk_supplier_return_lines_variants FOREIGN KEY (variant_id) REFERENCES variants (id) ON DELETE RESTRICT;
                CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON money_moves FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON supplier_returns FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON supplier_return_lines FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "money_moves");

            migrationBuilder.DropTable(
                name: "supplier_return_lines");

            migrationBuilder.DropTable(
                name: "supplier_returns");

            migrationBuilder.DropColumn(
                name: "paid_from",
                table: "goods_receipts");

            migrationBuilder.DropColumn(
                name: "cash_shift_id",
                table: "expenses");
        }
    }
}
