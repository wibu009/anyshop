using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class AiWorkers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ai_workers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    job = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    responsible_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    key_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    key_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_worked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    locked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    lock_reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    hour_started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    requests_this_hour = table.Column<int>(type: "integer", nullable: false),
                    day_started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    read_today = table.Column<int>(type: "integer", nullable: false),
                    changed_today = table.Column<int>(type: "integer", nullable: false),
                    limits_changed_per_day = table.Column<int>(type: "integer", nullable: false),
                    limits_read_per_day = table.Column<int>(type: "integer", nullable: false),
                    limits_requests_per_hour = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ai_workers", x => x.id);
                    table.ForeignKey(
                        name: "fk_ai_workers_users_responsible_user_id",
                        column: x => x.responsible_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reorder_suggestions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    variant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(28,4)", precision: 28, scale: 4, nullable: false),
                    reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ordered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    decided_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                    decided_by_on_behalf_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    decided_by_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reorder_suggestions", x => x.id);
                    table.ForeignKey(
                        name: "fk_reorder_suggestions_locations_location_id",
                        column: x => x.location_id,
                        principalTable: "locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ai_workers_key_hash",
                table: "ai_workers",
                column: "key_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_ai_workers_responsible_user_id",
                table: "ai_workers",
                column: "responsible_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_reorder_suggestions_location_id",
                table: "reorder_suggestions",
                column: "location_id");

            migrationBuilder.CreateIndex(
                name: "ix_reorder_suggestions_variant_id_location_id",
                table: "reorder_suggestions",
                columns: new[] { "variant_id", "location_id" },
                unique: true,
                filter: "status = 'Open'");

            migrationBuilder.Sql(
                """
                ALTER TABLE reorder_suggestions ADD CONSTRAINT fk_reorder_suggestions_variant_id FOREIGN KEY (variant_id) REFERENCES variants (id);
                CREATE TRIGGER no_delete BEFORE DELETE OR TRUNCATE ON ai_workers FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                CREATE TRIGGER no_delete BEFORE DELETE OR TRUNCATE ON reorder_suggestions FOR EACH STATEMENT EXECUTE FUNCTION reject_change();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ai_workers");

            migrationBuilder.DropTable(
                name: "reorder_suggestions");
        }
    }
}
