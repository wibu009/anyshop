using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class PaymentGateways : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "gateway_setups",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    gateway = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    environment = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    values = table.Column<string>(type: "jsonb", nullable: false),
                    secrets = table.Column<string>(type: "text", nullable: true),
                    is_current = table.Column<bool>(type: "boolean", nullable: false),
                    tested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_gateway_setups", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    done_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_error = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_outbox_messages", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "gateway_payments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    setup_id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: true),
                    amount = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    received_amount = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    number = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    detail = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_gateway_payments", x => x.id);
                    table.ForeignKey(
                        name: "fk_gateway_payments_gateway_setups_setup_id",
                        column: x => x.setup_id,
                        principalTable: "gateway_setups",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "gateway_refunds",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    needs_person = table.Column<bool>(type: "boolean", nullable: false),
                    detail = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    requested_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_by_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    requested_by_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_gateway_refunds", x => x.id);
                    table.ForeignKey(
                        name: "fk_gateway_refunds_gateway_payments_payment_id",
                        column: x => x.payment_id,
                        principalTable: "gateway_payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_gateway_payments_order_id",
                table: "gateway_payments",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "ix_gateway_payments_setup_id",
                table: "gateway_payments",
                column: "setup_id");

            migrationBuilder.CreateIndex(
                name: "ix_gateway_refunds_order_id",
                table: "gateway_refunds",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "ix_gateway_refunds_payment_id",
                table: "gateway_refunds",
                column: "payment_id",
                unique: true,
                filter: "status = 'Waiting'");

            migrationBuilder.CreateIndex(
                name: "ix_gateway_setups_gateway",
                table: "gateway_setups",
                column: "gateway",
                unique: true,
                filter: "is_current");

            migrationBuilder.CreateIndex(
                name: "ix_gateway_setups_is_enabled",
                table: "gateway_setups",
                column: "is_enabled",
                unique: true,
                filter: "is_enabled");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_messages_next_attempt_at",
                table: "outbox_messages",
                column: "next_attempt_at",
                filter: "done_at IS NULL");

            migrationBuilder.Sql("ALTER TABLE gateway_payments ADD CONSTRAINT fk_gateway_payments_order_id FOREIGN KEY (order_id) REFERENCES orders (id);");
            migrationBuilder.Sql("ALTER TABLE gateway_refunds ADD CONSTRAINT fk_gateway_refunds_order_id FOREIGN KEY (order_id) REFERENCES orders (id);");

            // Money that a gateway confirmed is confirmed forever, and a finished refund stays as it is.
            migrationBuilder.Sql(
                """
                CREATE TRIGGER no_delete BEFORE DELETE OR TRUNCATE ON gateway_setups FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                CREATE TRIGGER no_delete BEFORE DELETE OR TRUNCATE ON gateway_payments FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                CREATE TRIGGER no_delete BEFORE DELETE OR TRUNCATE ON gateway_refunds FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                CREATE TRIGGER no_change BEFORE UPDATE ON gateway_payments FOR EACH ROW
                    WHEN (OLD.status = 'Paid' OR OLD.amount <> NEW.amount OR OLD.order_id IS DISTINCT FROM NEW.order_id) EXECUTE FUNCTION reject_change();
                CREATE TRIGGER no_change BEFORE UPDATE ON gateway_refunds FOR EACH ROW
                    WHEN (OLD.status <> 'Waiting' OR OLD.amount <> NEW.amount OR OLD.payment_id <> NEW.payment_id) EXECUTE FUNCTION reject_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "gateway_refunds");

            migrationBuilder.DropTable(
                name: "outbox_messages");

            migrationBuilder.DropTable(
                name: "gateway_payments");

            migrationBuilder.DropTable(
                name: "gateway_setups");
        }
    }
}
