using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class Tabs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "tab_id",
                table: "orders",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "tabs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    opened_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tabs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "tab_rounds",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tab_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tab_rounds", x => x.id);
                    table.ForeignKey(
                        name: "fk_tab_rounds_tabs_tab_id",
                        column: x => x.tab_id,
                        principalTable: "tabs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tab_lines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tab_id = table.Column<Guid>(type: "uuid", nullable: false),
                    round_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    variant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    options = table.Column<string>(type: "text", nullable: false),
                    sku = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    extras = table.Column<string>(type: "jsonb", nullable: false),
                    note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    unit_price = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    cancelled = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    paid = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tab_lines", x => x.id);
                    table.ForeignKey(
                        name: "fk_tab_lines_tab_rounds_round_id",
                        column: x => x.round_id,
                        principalTable: "tab_rounds",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_tab_lines_tabs_tab_id",
                        column: x => x.tab_id,
                        principalTable: "tabs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tab_removals",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tab_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tab_removals", x => x.id);
                    table.ForeignKey(
                        name: "fk_tab_removals_tab_lines_line_id",
                        column: x => x.line_id,
                        principalTable: "tab_lines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_tab_removals_tabs_tab_id",
                        column: x => x.tab_id,
                        principalTable: "tabs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_orders_tab_id",
                table: "orders",
                column: "tab_id",
                filter: "tab_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_tab_lines_round_id",
                table: "tab_lines",
                column: "round_id");

            migrationBuilder.CreateIndex(
                name: "ix_tab_lines_tab_id",
                table: "tab_lines",
                column: "tab_id");

            migrationBuilder.CreateIndex(
                name: "ix_tab_removals_created_at",
                table: "tab_removals",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_tab_removals_line_id",
                table: "tab_removals",
                column: "line_id");

            migrationBuilder.CreateIndex(
                name: "ix_tab_removals_tab_id",
                table: "tab_removals",
                column: "tab_id");

            migrationBuilder.CreateIndex(
                name: "ix_tab_rounds_tab_id",
                table: "tab_rounds",
                column: "tab_id");

            migrationBuilder.CreateIndex(
                name: "ix_tabs_location_id_name_key",
                table: "tabs",
                columns: new[] { "location_id", "name_key" },
                unique: true,
                filter: "closed_at IS NULL");

            migrationBuilder.AddForeignKey(
                name: "fk_orders_tab_tab_id",
                table: "orders",
                column: "tab_id",
                principalTable: "tabs",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql(
                """
                ALTER TABLE tabs ADD CONSTRAINT fk_tabs_location_id FOREIGN KEY (location_id) REFERENCES locations (id);
                ALTER TABLE tab_lines ADD CONSTRAINT fk_tab_lines_variant_id FOREIGN KEY (variant_id) REFERENCES variants (id);
                ALTER TABLE tab_lines ADD CONSTRAINT ck_tab_lines_open CHECK (cancelled >= 0 AND paid >= 0 AND cancelled + paid <= quantity);
                CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON tab_rounds FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON tab_removals FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                CREATE TRIGGER no_delete BEFORE DELETE OR TRUNCATE ON tabs FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                CREATE TRIGGER no_delete BEFORE DELETE OR TRUNCATE ON tab_lines FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_orders_tab_tab_id",
                table: "orders");

            migrationBuilder.DropTable(
                name: "tab_removals");

            migrationBuilder.DropTable(
                name: "tab_lines");

            migrationBuilder.DropTable(
                name: "tab_rounds");

            migrationBuilder.DropTable(
                name: "tabs");

            migrationBuilder.DropIndex(
                name: "ix_orders_tab_id",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "tab_id",
                table: "orders");
        }
    }
}
