using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ThuVienDienTuApi.Migrations
{
    /// <inheritdoc />
    public partial class add_wallet_transaction : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
      name: "WalletTransactions",
      columns: table => new
      {
          Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
          UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
          Amount = table.Column<int>(type: "int", nullable: false),
          BalanceAfter = table.Column<int>(type: "int", nullable: false),
          Type = table.Column<string>(type: "nvarchar(450)", nullable: false),
          Description = table.Column<string>(type: "nvarchar(max)", nullable: false),
          ReferenceId = table.Column<string>(type: "nvarchar(max)", nullable: false),
          ReferenceType = table.Column<string>(type: "nvarchar(max)", nullable: false),
          CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
      },
      constraints: table =>
      {
          table.PrimaryKey("PK_WalletTransactions", x => x.Id);
          table.ForeignKey(
              name: "FK_WalletTransactions_Users_UserId",
              column: x => x.UserId,
              principalTable: "Users",
              principalColumn: "Id",
              onDelete: ReferentialAction.Cascade);
      });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
    name: "WalletTransactions");
        }
    }
}
