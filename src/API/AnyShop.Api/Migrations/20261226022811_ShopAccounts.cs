using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class ShopAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "account_id",
                table: "orders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<List<string>>(
                name: "account_tracking_hashes",
                table: "orders",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.CreateTable(
                name: "product_reviews",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rating = table.Column<int>(type: "integer", nullable: false),
                    text = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    decided_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                    decided_by_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    decided_by_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_product_reviews", x => x.id);
                    table.CheckConstraint("ck_product_reviews_rating", "rating BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "fk_product_reviews_orders_order_id",
                        column: x => x.order_id,
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "shop_accounts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    addresses = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shop_accounts", x => x.id);
                    table.ForeignKey(
                        name: "fk_shop_accounts_customer_customer_id",
                        column: x => x.customer_id,
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "shop_account_sessions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    secret_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shop_account_sessions", x => x.id);
                    table.ForeignKey(
                        name: "fk_shop_account_sessions_shop_accounts_account_id",
                        column: x => x.account_id,
                        principalTable: "shop_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "shop_wishes",
                columns: table => new
                {
                    account_id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shop_wishes", x => new { x.account_id, x.product_id });
                    table.ForeignKey(
                        name: "fk_shop_wishes_shop_accounts_account_id",
                        column: x => x.account_id,
                        principalTable: "shop_accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_orders_account_id",
                table: "orders",
                column: "account_id",
                filter: "account_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_orders_account_tracking_hashes",
                table: "orders",
                column: "account_tracking_hashes")
                .Annotation("Npgsql:IndexMethod", "gin");

            migrationBuilder.CreateIndex(
                name: "ix_product_reviews_order_id_product_id",
                table: "product_reviews",
                columns: new[] { "order_id", "product_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_product_reviews_product_id_created_at",
                table: "product_reviews",
                columns: new[] { "product_id", "created_at" },
                filter: "status = 'Approved'");

            migrationBuilder.CreateIndex(
                name: "ix_shop_account_sessions_account_id",
                table: "shop_account_sessions",
                column: "account_id");

            migrationBuilder.CreateIndex(
                name: "ix_shop_account_sessions_secret_hash",
                table: "shop_account_sessions",
                column: "secret_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_shop_accounts_customer_id",
                table: "shop_accounts",
                column: "customer_id",
                unique: true,
                filter: "customer_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_shop_accounts_email",
                table: "shop_accounts",
                column: "email",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_orders_shop_accounts_account_id",
                table: "orders",
                column: "account_id",
                principalTable: "shop_accounts",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            // The products belong to another module.
            migrationBuilder.Sql(
                """
                ALTER TABLE orders ALTER COLUMN account_tracking_hashes DROP DEFAULT;
                ALTER TABLE shop_wishes ADD CONSTRAINT fk_shop_wishes_product_id FOREIGN KEY (product_id) REFERENCES products (id) ON DELETE CASCADE;
                CREATE INDEX ix_shop_wishes_product_id ON shop_wishes (product_id);
                ALTER TABLE product_reviews ADD CONSTRAINT fk_product_reviews_product_id FOREIGN KEY (product_id) REFERENCES products (id);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_orders_shop_accounts_account_id",
                table: "orders");

            migrationBuilder.DropTable(
                name: "product_reviews");

            migrationBuilder.DropTable(
                name: "shop_account_sessions");

            migrationBuilder.DropTable(
                name: "shop_wishes");

            migrationBuilder.DropTable(
                name: "shop_accounts");

            migrationBuilder.DropIndex(
                name: "ix_orders_account_id",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_account_tracking_hashes",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "account_id",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "account_tracking_hashes",
                table: "orders");
        }
    }
}
