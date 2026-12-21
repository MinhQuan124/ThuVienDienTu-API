using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ThuVienDienTuApi.Migrations
{
    /// <inheritdoc />
    public partial class AddReadingFormatToUserBookRead : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReadingFormat",
                table: "UserBookReads",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReadingFormat",
                table: "UserBookReads");
        }
    }
}
