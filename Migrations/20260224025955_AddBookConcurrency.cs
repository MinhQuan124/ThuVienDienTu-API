using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ThuVienDienTuApi.Migrations
{
    /// <inheritdoc />
    public partial class AddBookConcurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "Books",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.CreateIndex(
                name: "IX_RentalPlans_SortOrder",
                table: "RentalPlans",
                column: "SortOrder");

            migrationBuilder.CreateIndex(
                name: "IX_CoinTransactions_CreatedAt",
                table: "CoinTransactions",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_BookRentals_UserId_IsActive",
                table: "BookRentals",
                columns: new[] { "UserId", "IsActive" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RentalPlans_SortOrder",
                table: "RentalPlans");

            migrationBuilder.DropIndex(
                name: "IX_CoinTransactions_CreatedAt",
                table: "CoinTransactions");

            migrationBuilder.DropIndex(
                name: "IX_BookRentals_UserId_IsActive",
                table: "BookRentals");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "Books");
        }
    }
}
