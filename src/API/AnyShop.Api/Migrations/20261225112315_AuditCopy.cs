using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class AuditCopy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "audit_copy",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    storage_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    last_entry_id = table.Column<long>(type: "bigint", nullable: false),
                    next_entry_id = table.Column<long>(type: "bigint", nullable: true),
                    next_after = table.Column<long>(type: "bigint", nullable: true),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    failing_since = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    was_reported = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_copy", x => x.id);
                    table.CheckConstraint("ck_audit_copy_one_row", "id = 1");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_copy");
        }
    }
}
