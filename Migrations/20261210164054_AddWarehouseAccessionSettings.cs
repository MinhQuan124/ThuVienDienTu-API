using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ThuVienDienTuApi.Migrations
{
    /// <inheritdoc />
    public partial class AddWarehouseAccessionSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AccessionNumberLength",
                table: "Warehouses",
                type: "int",
                nullable: false,
                defaultValue: 6);

            migrationBuilder.AddColumn<string>(
                name: "AccessionPrefix",
                table: "Warehouses",
                type: "nvarchar(12)",
                maxLength: 12,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<long>(
                name: "NextAccessionNumber",
                table: "Warehouses",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);

            migrationBuilder.AddColumn<string>(
                name: "CreatedByName",
                table: "Books",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CreatedByUserId",
                table: "Books",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Warehouses_AccessionPrefix",
                table: "Warehouses",
                column: "AccessionPrefix",
                unique: true,
                filter: "[AccessionPrefix] <> ''");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Warehouses_AccessionPrefix",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "AccessionNumberLength",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "AccessionPrefix",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "NextAccessionNumber",
                table: "Warehouses");

            migrationBuilder.DropColumn(
                name: "CreatedByName",
                table: "Books");

            migrationBuilder.DropColumn(
                name: "CreatedByUserId",
                table: "Books");
        }
    }
}
