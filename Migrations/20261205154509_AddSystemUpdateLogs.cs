using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ThuVienDienTuApi.Migrations
{
    /// <inheritdoc />
    public partial class AddSystemUpdateLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SystemUpdateLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Version = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", maxLength: 5000, nullable: false),
                    ChangedItems = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DeployedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DeployedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    DeployedByName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SystemUpdateLogs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SystemUpdateLogs_Category_DeployedAt",
                table: "SystemUpdateLogs",
                columns: new[] { "Category", "DeployedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SystemUpdateLogs_DeployedAt",
                table: "SystemUpdateLogs",
                column: "DeployedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SystemUpdateLogs_Status_DeployedAt",
                table: "SystemUpdateLogs",
                columns: new[] { "Status", "DeployedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SystemUpdateLogs");
        }
    }
}
