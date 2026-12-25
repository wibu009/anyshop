using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class TableCodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "table_codes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_table_codes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "guest_requests",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    table_code_id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    table_name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    lines = table.Column<string>(type: "jsonb", nullable: false),
                    fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_guest_requests", x => x.id);
                    table.ForeignKey(
                        name: "fk_guest_requests_table_codes_table_code_id",
                        column: x => x.table_code_id,
                        principalTable: "table_codes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_guest_requests_created_at",
                table: "guest_requests",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_guest_requests_location_id",
                table: "guest_requests",
                column: "location_id");

            migrationBuilder.CreateIndex(
                name: "ix_guest_requests_table_code_id",
                table: "guest_requests",
                column: "table_code_id");

            migrationBuilder.CreateIndex(
                name: "ix_table_codes_code",
                table: "table_codes",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_table_codes_location_id_name_key",
                table: "table_codes",
                columns: new[] { "location_id", "name_key" },
                unique: true,
                filter: "ended_at IS NULL");

            migrationBuilder.Sql(
                """
                ALTER TABLE table_codes ADD CONSTRAINT fk_table_codes_location_id FOREIGN KEY (location_id) REFERENCES locations (id);
                ALTER TABLE guest_requests ADD CONSTRAINT fk_guest_requests_location_id FOREIGN KEY (location_id) REFERENCES locations (id);
                CREATE TRIGGER no_delete BEFORE DELETE OR TRUNCATE ON table_codes FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "guest_requests");

            migrationBuilder.DropTable(
                name: "table_codes");
        }
    }
}
