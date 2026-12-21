
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ThuVienDienTuApi.Migrations
{
    /// <inheritdoc />
    public partial class FixPendingModelChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Xóa khóa ngoại thừa UserId1
            migrationBuilder.DropForeignKey(
                name: "FK_BookBorrows_Users_UserId1",
                table: "BookBorrows");

            // Xóa index của UserId1
            migrationBuilder.DropIndex(
                name: "IX_BookBorrows_UserId1",
                table: "BookBorrows");

            // Xóa cột UserId1 thừa
            migrationBuilder.DropColumn(
                name: "UserId1",
                table: "BookBorrows");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Khôi phục cột UserId1 nếu rollback Migration
            migrationBuilder.AddColumn<string>(
                name: "UserId1",
                table: "BookBorrows",
                type: "nvarchar(450)",
                nullable: true);

            // Khôi phục index
            migrationBuilder.CreateIndex(
                name: "IX_BookBorrows_UserId1",
                table: "BookBorrows",
                column: "UserId1");

            // Khôi phục khóa ngoại
            migrationBuilder.AddForeignKey(
                name: "FK_BookBorrows_Users_UserId1",
                table: "BookBorrows",
                column: "UserId1",
                principalTable: "Users",
                principalColumn: "Id");
        }
    }
}
