using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class Points : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "points_discount",
                table: "orders",
                type: "numeric(28,4)",
                precision: 28,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<long>(
                name: "points_spent",
                table: "orders",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "point_moves",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    points = table.Column<long>(type: "bigint", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    return_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_point_moves", x => x.id);
                    table.ForeignKey(
                        name: "fk_point_moves_customers_customer_id",
                        column: x => x.customer_id,
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_point_moves_order_order_id",
                        column: x => x.order_id,
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_point_moves_return_return_id",
                        column: x => x.return_id,
                        principalTable: "returns",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_point_moves_customer_id",
                table: "point_moves",
                column: "customer_id");

            migrationBuilder.CreateIndex(
                name: "ix_point_moves_order_id",
                table: "point_moves",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "ix_point_moves_return_id",
                table: "point_moves",
                column: "return_id");

            // Only the reason of a correction can go away, when the customer asks to be forgotten.
            migrationBuilder.Sql(
                """
                CREATE FUNCTION reject_change_except_reason() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF NEW.reason IS NOT NULL OR to_jsonb(NEW) - 'reason' IS DISTINCT FROM to_jsonb(OLD) - 'reason' THEN
                        RAISE EXCEPTION 'Rows of % are never changed. Add a new one that reverses the old one.', TG_TABLE_NAME;
                    END IF;
                    RETURN NEW;
                END $$;
                CREATE TRIGGER only_forgets BEFORE UPDATE ON point_moves FOR EACH ROW EXECUTE FUNCTION reject_change_except_reason();
                CREATE TRIGGER no_delete BEFORE DELETE OR TRUNCATE ON point_moves FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "point_moves");

            migrationBuilder.Sql("DROP FUNCTION reject_change_except_reason();");

            migrationBuilder.DropColumn(
                name: "points_discount",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "points_spent",
                table: "orders");
        }
    }
}
