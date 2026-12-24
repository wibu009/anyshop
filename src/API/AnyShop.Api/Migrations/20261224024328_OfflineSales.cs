using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class OfflineSales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "offline_tills",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    requested_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_by_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    requested_by_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_offline_tills", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "offline_sales",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    till_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    total = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    sold_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    sold_by = table.Column<Guid>(type: "uuid", nullable: false),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    content = table.Column<string>(type: "text", nullable: false),
                    fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    problems = table.Column<string[]>(type: "text[]", nullable: false),
                    reviewed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    review_note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    received_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                    received_by_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    received_by_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    reviewed_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reviewed_by_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reviewed_by_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_offline_sales", x => x.id);
                    table.ForeignKey(
                        name: "fk_offline_sales_offline_tills_till_id",
                        column: x => x.till_id,
                        principalTable: "offline_tills",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_offline_sales_received_at",
                table: "offline_sales",
                column: "received_at",
                filter: "reviewed_at IS NULL AND (status = 'Waiting' OR cardinality(problems) > 0)");

            migrationBuilder.CreateIndex(
                name: "ix_offline_sales_till_id",
                table: "offline_sales",
                column: "till_id");

            migrationBuilder.CreateIndex(
                name: "ix_offline_tills_number",
                table: "offline_tills",
                column: "number",
                unique: true);

            migrationBuilder.Sql(
                """
                ALTER TABLE offline_tills ADD CONSTRAINT fk_offline_tills_location_id FOREIGN KEY (location_id) REFERENCES locations (id);
                CREATE TRIGGER no_delete BEFORE DELETE OR TRUNCATE ON offline_tills FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                CREATE TRIGGER no_delete BEFORE DELETE OR TRUNCATE ON offline_sales FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                CREATE TRIGGER no_change BEFORE UPDATE ON offline_sales FOR EACH ROW
                    WHEN (OLD.content <> NEW.content OR OLD.total <> NEW.total OR (OLD.status <> 'Waiting' AND OLD.status <> NEW.status)) EXECUTE FUNCTION reject_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "offline_sales");

            migrationBuilder.DropTable(
                name: "offline_tills");
        }
    }
}
