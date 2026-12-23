using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class ThreeShops : Migration
    {
        private static readonly (string Table, string Column, string Target)[] CrossModuleLinks =
        [
            ("stock_units", "variant_id", "variants"),
            ("stock_units", "order_id", "orders"),
            ("order_lines", "unit_id", "stock_units"),
            ("stock_write_off_lines", "variant_id", "variants"),
            ("stock_count_lines", "variant_id", "variants"),
            ("cash_shifts", "location_id", "locations"),
        ];

        private static readonly string[] AppendOnlyTables = ["cash_movements", "stock_write_offs", "stock_write_off_lines"];

        private static readonly string[] NeverDeletedTables = ["cash_shifts", "stock_units", "stock_counts", "stock_count_lines", "suppliers"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_variants_product_id",
                table: "variants");

            migrationBuilder.AddColumn<string>(
                name: "barcode",
                table: "variants",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_archived",
                table: "variants",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "option_values",
                table: "variants",
                type: "jsonb",
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AddColumn<Guid>(
                name: "unit_id",
                table: "stock_movements",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "amount",
                table: "return_lines",
                type: "numeric(28,4)",
                precision: 28,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "tax_amount",
                table: "return_lines",
                type: "numeric(28,4)",
                precision: 28,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "cash_shift_id",
                table: "refunds",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "sku",
                table: "products",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "options",
                table: "product_types",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<decimal>(
                name: "tax_rate",
                table: "product_types",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "cash_received",
                table: "payments",
                type: "numeric(28,4)",
                precision: 28,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "cash_shift_id",
                table: "payments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "discount_reason",
                table: "orders",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "exchange_return_id",
                table: "orders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "prices_include_tax",
                table: "orders",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "returnable_until",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "discount",
                table: "order_lines",
                type: "numeric(28,4)",
                precision: 28,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "options",
                table: "order_lines",
                type: "character varying(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "order_discount",
                table: "order_lines",
                type: "numeric(28,4)",
                precision: 28,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "serial",
                table: "order_lines",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "tax_amount",
                table: "order_lines",
                type: "numeric(28,4)",
                precision: 28,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "tax_rate",
                table: "order_lines",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "unit_id",
                table: "order_lines",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "supplier_id",
                table: "goods_receipts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "supplier_reference",
                table: "goods_receipts",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            FillNewColumns(migrationBuilder);

            migrationBuilder.CreateTable(
                name: "cash_shifts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    register = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    opening_float = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    opened_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    expected_cash = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: true),
                    counted_cash = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: true),
                    closing_note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    closed_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                    closed_by_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    closed_by_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    opened_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                    opened_by_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    opened_by_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cash_shifts", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "stock_counts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_counts", x => x.id);
                    table.ForeignKey(
                        name: "fk_stock_counts_location_location_id",
                        column: x => x.location_id,
                        principalTable: "locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_units",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    variant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    serial = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    unit_cost = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    price = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: true),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    goods_receipt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_units", x => x.id);
                    table.ForeignKey(
                        name: "fk_stock_units_goods_receipts_goods_receipt_id",
                        column: x => x.goods_receipt_id,
                        principalTable: "goods_receipts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stock_units_locations_location_id",
                        column: x => x.location_id,
                        principalTable: "locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_write_offs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reason = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_write_offs", x => x.id);
                    table.ForeignKey(
                        name: "fk_stock_write_offs_locations_location_id",
                        column: x => x.location_id,
                        principalTable: "locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "suppliers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    is_archived = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_suppliers", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "cash_movements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cash_shift_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cash_movements", x => x.id);
                    table.ForeignKey(
                        name: "fk_cash_movements_cash_shift_cash_shift_id",
                        column: x => x.cash_shift_id,
                        principalTable: "cash_shifts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_count_lines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_count_id = table.Column<Guid>(type: "uuid", nullable: false),
                    variant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    expected = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    counted = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: true),
                    expected_serials = table.Column<string[]>(type: "text[]", nullable: true),
                    counted_serials = table.Column<string[]>(type: "text[]", nullable: true),
                    difference = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_count_lines", x => x.id);
                    table.ForeignKey(
                        name: "fk_stock_count_lines_stock_counts_stock_count_id",
                        column: x => x.stock_count_id,
                        principalTable: "stock_counts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_write_off_lines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_write_off_id = table.Column<Guid>(type: "uuid", nullable: false),
                    variant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unit_id = table.Column<Guid>(type: "uuid", nullable: true),
                    quantity = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    unit_cost = table.Column<decimal>(type: "numeric(28,6)", precision: 28, scale: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_write_off_lines", x => x.id);
                    table.ForeignKey(
                        name: "fk_stock_write_off_lines_stock_units_unit_id",
                        column: x => x.unit_id,
                        principalTable: "stock_units",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stock_write_off_lines_stock_write_offs_stock_write_off_id",
                        column: x => x.stock_write_off_id,
                        principalTable: "stock_write_offs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_variants_barcode",
                table: "variants",
                column: "barcode",
                unique: true,
                filter: "NOT is_archived");

            migrationBuilder.CreateIndex(
                name: "ix_variants_product_id_option_values",
                table: "variants",
                columns: new[] { "product_id", "option_values" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_stock_movements_unit_id",
                table: "stock_movements",
                column: "unit_id");

            migrationBuilder.CreateIndex(
                name: "ix_refunds_cash_shift_id",
                table: "refunds",
                column: "cash_shift_id");

            migrationBuilder.CreateIndex(
                name: "ix_payments_cash_shift_id",
                table: "payments",
                column: "cash_shift_id");

            migrationBuilder.CreateIndex(
                name: "ix_orders_exchange_return_id",
                table: "orders",
                column: "exchange_return_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_goods_receipts_created_at",
                table: "goods_receipts",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_goods_receipts_supplier_id",
                table: "goods_receipts",
                column: "supplier_id");

            migrationBuilder.CreateIndex(
                name: "ix_cash_movements_cash_shift_id",
                table: "cash_movements",
                column: "cash_shift_id");

            migrationBuilder.CreateIndex(
                name: "ix_cash_shifts_open_register",
                table: "cash_shifts",
                columns: new[] { "location_id", "register" },
                unique: true,
                filter: "closed_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_cash_shifts_opened_at",
                table: "cash_shifts",
                column: "opened_at");

            migrationBuilder.CreateIndex(
                name: "ix_stock_count_lines_stock_count_id_variant_id",
                table: "stock_count_lines",
                columns: new[] { "stock_count_id", "variant_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_stock_counts_location_id",
                table: "stock_counts",
                column: "location_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_units_goods_receipt_id",
                table: "stock_units",
                column: "goods_receipt_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_units_location_id",
                table: "stock_units",
                column: "location_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_units_serial",
                table: "stock_units",
                column: "serial");

            migrationBuilder.CreateIndex(
                name: "ix_stock_units_variant_id_serial",
                table: "stock_units",
                columns: new[] { "variant_id", "serial" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_stock_write_off_lines_stock_write_off_id",
                table: "stock_write_off_lines",
                column: "stock_write_off_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_write_off_lines_unit_id",
                table: "stock_write_off_lines",
                column: "unit_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_write_offs_location_id",
                table: "stock_write_offs",
                column: "location_id");

            migrationBuilder.AddForeignKey(
                name: "fk_goods_receipts_supplier_supplier_id",
                table: "goods_receipts",
                column: "supplier_id",
                principalTable: "suppliers",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_orders_return_exchange_return_id",
                table: "orders",
                column: "exchange_return_id",
                principalTable: "returns",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_payments_cash_shifts_cash_shift_id",
                table: "payments",
                column: "cash_shift_id",
                principalTable: "cash_shifts",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_refunds_cash_shifts_cash_shift_id",
                table: "refunds",
                column: "cash_shift_id",
                principalTable: "cash_shifts",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_stock_movements_stock_unit_unit_id",
                table: "stock_movements",
                column: "unit_id",
                principalTable: "stock_units",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            foreach (var (table, column, target) in CrossModuleLinks)
            {
                migrationBuilder.Sql(
                    $"ALTER TABLE {table} ADD CONSTRAINT fk_{table}_{column} FOREIGN KEY ({column}) REFERENCES {target} (id);");
            }

            foreach (var table in AppendOnlyTables)
            {
                migrationBuilder.Sql(
                    $"CREATE TRIGGER append_only BEFORE UPDATE OR DELETE OR TRUNCATE ON {table} FOR EACH STATEMENT EXECUTE FUNCTION reject_change();");
            }

            foreach (var table in NeverDeletedTables)
            {
                migrationBuilder.Sql(
                    $"CREATE TRIGGER no_delete BEFORE DELETE OR TRUNCATE ON {table} FOR EACH STATEMENT EXECUTE FUNCTION reject_change();");
            }

            // A finished shift or count never changes again (rules 7.7 and 3.6).
            migrationBuilder.Sql(
                """
                CREATE TRIGGER closed_is_final BEFORE UPDATE ON cash_shifts
                FOR EACH ROW WHEN (OLD.closed_at IS NOT NULL) EXECUTE FUNCTION reject_change();
                CREATE TRIGGER finished_is_final BEFORE UPDATE ON stock_counts
                FOR EACH ROW WHEN (OLD.status <> 'Open') EXECUTE FUNCTION reject_change();
                """);
        }

        /// <summary>Existing records get the values they would have had. Finished records are only completed, not changed.</summary>
        private static void FillNewColumns(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(
            """
            UPDATE products p SET sku = v.sku FROM variants v WHERE v.product_id = p.id;

            ALTER TABLE return_lines DISABLE TRIGGER append_only;
            UPDATE return_lines r SET amount = l.line_total FROM order_lines l WHERE l.id = r.order_line_id;
            ALTER TABLE return_lines ENABLE TRIGGER append_only;

            ALTER TABLE variants ALTER COLUMN option_values DROP DEFAULT, ALTER COLUMN is_archived DROP DEFAULT;
            ALTER TABLE products ALTER COLUMN sku DROP DEFAULT;
            ALTER TABLE product_types ALTER COLUMN options DROP DEFAULT, ALTER COLUMN tax_rate DROP DEFAULT;
            ALTER TABLE return_lines ALTER COLUMN amount DROP DEFAULT, ALTER COLUMN tax_amount DROP DEFAULT;
            ALTER TABLE orders ALTER COLUMN prices_include_tax DROP DEFAULT;
            ALTER TABLE order_lines ALTER COLUMN options DROP DEFAULT, ALTER COLUMN discount DROP DEFAULT,
                ALTER COLUMN order_discount DROP DEFAULT, ALTER COLUMN tax_rate DROP DEFAULT, ALTER COLUMN tax_amount DROP DEFAULT;
            """);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var (table, column, _) in CrossModuleLinks)
            {
                migrationBuilder.Sql($"ALTER TABLE {table} DROP CONSTRAINT fk_{table}_{column};");
            }

            migrationBuilder.DropForeignKey(
                name: "fk_goods_receipts_supplier_supplier_id",
                table: "goods_receipts");

            migrationBuilder.DropForeignKey(
                name: "fk_orders_return_exchange_return_id",
                table: "orders");

            migrationBuilder.DropForeignKey(
                name: "fk_payments_cash_shifts_cash_shift_id",
                table: "payments");

            migrationBuilder.DropForeignKey(
                name: "fk_refunds_cash_shifts_cash_shift_id",
                table: "refunds");

            migrationBuilder.DropForeignKey(
                name: "fk_stock_movements_stock_unit_unit_id",
                table: "stock_movements");

            migrationBuilder.DropTable(
                name: "cash_movements");

            migrationBuilder.DropTable(
                name: "stock_count_lines");

            migrationBuilder.DropTable(
                name: "stock_write_off_lines");

            migrationBuilder.DropTable(
                name: "suppliers");

            migrationBuilder.DropTable(
                name: "cash_shifts");

            migrationBuilder.DropTable(
                name: "stock_counts");

            migrationBuilder.DropTable(
                name: "stock_units");

            migrationBuilder.DropTable(
                name: "stock_write_offs");

            migrationBuilder.DropIndex(
                name: "ix_variants_barcode",
                table: "variants");

            migrationBuilder.DropIndex(
                name: "ix_variants_product_id_option_values",
                table: "variants");

            migrationBuilder.DropIndex(
                name: "ix_stock_movements_unit_id",
                table: "stock_movements");

            migrationBuilder.DropIndex(
                name: "ix_refunds_cash_shift_id",
                table: "refunds");

            migrationBuilder.DropIndex(
                name: "ix_payments_cash_shift_id",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "ix_orders_exchange_return_id",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_goods_receipts_created_at",
                table: "goods_receipts");

            migrationBuilder.DropIndex(
                name: "ix_goods_receipts_supplier_id",
                table: "goods_receipts");

            migrationBuilder.DropColumn(
                name: "barcode",
                table: "variants");

            migrationBuilder.DropColumn(
                name: "is_archived",
                table: "variants");

            migrationBuilder.DropColumn(
                name: "option_values",
                table: "variants");

            migrationBuilder.DropColumn(
                name: "unit_id",
                table: "stock_movements");

            migrationBuilder.DropColumn(
                name: "amount",
                table: "return_lines");

            migrationBuilder.DropColumn(
                name: "tax_amount",
                table: "return_lines");

            migrationBuilder.DropColumn(
                name: "cash_shift_id",
                table: "refunds");

            migrationBuilder.DropColumn(
                name: "sku",
                table: "products");

            migrationBuilder.DropColumn(
                name: "options",
                table: "product_types");

            migrationBuilder.DropColumn(
                name: "tax_rate",
                table: "product_types");

            migrationBuilder.DropColumn(
                name: "cash_received",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "cash_shift_id",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "discount_reason",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "exchange_return_id",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "prices_include_tax",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "returnable_until",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "discount",
                table: "order_lines");

            migrationBuilder.DropColumn(
                name: "options",
                table: "order_lines");

            migrationBuilder.DropColumn(
                name: "order_discount",
                table: "order_lines");

            migrationBuilder.DropColumn(
                name: "serial",
                table: "order_lines");

            migrationBuilder.DropColumn(
                name: "tax_amount",
                table: "order_lines");

            migrationBuilder.DropColumn(
                name: "tax_rate",
                table: "order_lines");

            migrationBuilder.DropColumn(
                name: "unit_id",
                table: "order_lines");

            migrationBuilder.DropColumn(
                name: "supplier_id",
                table: "goods_receipts");

            migrationBuilder.DropColumn(
                name: "supplier_reference",
                table: "goods_receipts");

            migrationBuilder.CreateIndex(
                name: "ix_variants_product_id",
                table: "variants",
                column: "product_id");
        }
    }
}
