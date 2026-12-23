using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class DraftEditor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "updated_by_id",
                table: "configuration_drafts",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "updated_by_on_behalf_of_id",
                table: "configuration_drafts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "updated_by_type",
                table: "configuration_drafts",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            // Every revision so far has an audit entry that says who wrote it.
            migrationBuilder.Sql(
                """
                UPDATE configuration_drafts d SET updated_by_type = a.actor_type, updated_by_id = a.actor_id,
                    updated_by_on_behalf_of_id = a.actor_on_behalf_of_id
                FROM (
                    SELECT DISTINCT ON (subject_id) subject_id, actor_type, actor_id, actor_on_behalf_of_id FROM audit_entries
                    WHERE action IN ('draft.created', 'draft.edited', 'draft.moved') ORDER BY subject_id, id DESC
                ) a
                WHERE a.subject_id = d.id::text;
                ALTER TABLE configuration_drafts ALTER COLUMN updated_by_id DROP DEFAULT, ALTER COLUMN updated_by_type DROP DEFAULT;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "updated_by_id",
                table: "configuration_drafts");

            migrationBuilder.DropColumn(
                name: "updated_by_on_behalf_of_id",
                table: "configuration_drafts");

            migrationBuilder.DropColumn(
                name: "updated_by_type",
                table: "configuration_drafts");
        }
    }
}
