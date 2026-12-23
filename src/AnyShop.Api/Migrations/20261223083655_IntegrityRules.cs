using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <summary>
    /// Rules the EF model does not describe: links between tables of different modules, the order number
    /// sequence, and triggers that keep finished records from being changed or deleted.
    /// </summary>
    public partial class IntegrityRules : Migration
    {
        private static readonly (string Table, string Column, string Target)[] CrossModuleLinks =
        [
            ("goods_receipt_lines", "variant_id", "variants"),
            ("stock_movements", "variant_id", "variants"),
            ("stock_levels", "variant_id", "variants"),
            ("orders", "location_id", "locations"),
            ("order_lines", "variant_id", "variants"),
            ("payments", "order_id", "orders"),
            ("refunds", "order_id", "orders"),
            ("refunds", "return_id", "returns"),
            ("returns", "location_id", "locations"),
        ];

        private static readonly string[] AppendOnlyTables =
        [
            "stock_movements", "payments", "refunds", "order_lines", "returns", "return_lines", "goods_receipts", "goods_receipt_lines",
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE SEQUENCE order_numbers;");

            foreach (var (table, column, target) in CrossModuleLinks)
            {
                migrationBuilder.Sql(
                    $"ALTER TABLE {table} ADD CONSTRAINT fk_{table}_{column} FOREIGN KEY ({column}) REFERENCES {target} (id);");
            }

            migrationBuilder.Sql(
                """
                CREATE FUNCTION reject_change() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION '% on % is not allowed: add a new record instead', TG_OP, TG_TABLE_NAME;
                END $$;
                """);
            foreach (var table in AppendOnlyTables)
            {
                migrationBuilder.Sql(
                    $"CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON {table} FOR EACH STATEMENT EXECUTE FUNCTION reject_change();");
            }

            // The payment status of an order changes, but the order itself never disappears.
            migrationBuilder.Sql(
                "CREATE TRIGGER no_delete BEFORE DELETE OR TRUNCATE ON orders FOR EACH STATEMENT EXECUTE FUNCTION reject_change();");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER no_delete ON orders;");
            foreach (var table in AppendOnlyTables)
            {
                migrationBuilder.Sql($"DROP TRIGGER append_only ON {table};");
            }

            migrationBuilder.Sql("DROP FUNCTION reject_change();");
            foreach (var (table, column, _) in CrossModuleLinks)
            {
                migrationBuilder.Sql($"ALTER TABLE {table} DROP CONSTRAINT fk_{table}_{column};");
            }

            migrationBuilder.Sql("DROP SEQUENCE order_numbers;");
        }
    }
}
