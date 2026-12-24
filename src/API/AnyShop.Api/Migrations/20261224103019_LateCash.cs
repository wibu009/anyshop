using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AnyShop.Api.Migrations
{
    /// <inheritdoc />
    public partial class LateCash : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "counted_in_shift_id",
                table: "payments",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_payments_counted_in_shift_id",
                table: "payments",
                column: "counted_in_shift_id");

            migrationBuilder.AddForeignKey(
                name: "fk_payments_cash_shifts_counted_in_shift_id",
                table: "payments",
                column: "counted_in_shift_id",
                principalTable: "cash_shifts",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_payments_cash_shifts_counted_in_shift_id",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "ix_payments_counted_in_shift_id",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "counted_in_shift_id",
                table: "payments");
        }
    }
}
