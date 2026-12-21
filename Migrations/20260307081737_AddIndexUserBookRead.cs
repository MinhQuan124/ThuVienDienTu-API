using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ThuVienDienTuApi.Migrations
{
    /// <inheritdoc />
    public partial class AddIndexUserBookRead : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "UserId",
                table: "UserBookReads",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.CreateIndex(
                name: "IX_UserBookReads_UserId_BookId",
                table: "UserBookReads",
                columns: new[] { "UserId", "BookId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UserBookReads_UserId_BookId",
                table: "UserBookReads");

            migrationBuilder.AlterColumn<string>(
                name: "UserId",
                table: "UserBookReads",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");
        }
    }
}
