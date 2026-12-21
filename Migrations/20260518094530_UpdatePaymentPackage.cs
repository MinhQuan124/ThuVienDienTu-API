using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ThuVienDienTuApi.Migrations
{
    /// <inheritdoc />
    public partial class UpdatePaymentPackage : Migration
    {
        /// <inheritdoc />x
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PaymentPackages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Amount = table.Column<int>(type: "int", nullable: false),
                    CoinAmount = table.Column<int>(type: "int", nullable: false),
                    BonusCoin = table.Column<int>(type: "int", nullable: false),
                    IsRecommended = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentPackages", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentPackages_DisplayOrder",
                table: "PaymentPackages",
                column: "DisplayOrder");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentPackages_IsActive",
                table: "PaymentPackages",
                column: "IsActive");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PaymentPackages");
        }
    }
}
