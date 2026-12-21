using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ThuVienDienTuApi.Migrations
{
    /// <inheritdoc />
    public partial class AddBookReadingSlots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsConcurrentReadLimitEnabled",
                table: "Books",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "MaxConcurrentReaders",
                table: "Books",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OtherTitleInformation",
                table: "Books",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SeriesTitle",
                table: "Books",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ShelfLocation",
                table: "Books",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VolumeNumber",
                table: "Books",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VolumeTitle",
                table: "Books",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BookReadingSlots",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    BookId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    IsOccupied = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    AssignedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReleasedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookReadingSlots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BookReadingSlots_Books_BookId",
                        column: x => x.BookId,
                        principalTable: "Books",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BookReadingSlots_BookId_IsOccupied",
                table: "BookReadingSlots",
                columns: new[] { "BookId", "IsOccupied" });

            migrationBuilder.CreateIndex(
                name: "IX_BookReadingSlots_Code",
                table: "BookReadingSlots",
                column: "Code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BookReadingSlots");

            migrationBuilder.DropColumn(
                name: "IsConcurrentReadLimitEnabled",
                table: "Books");

            migrationBuilder.DropColumn(
                name: "MaxConcurrentReaders",
                table: "Books");

            migrationBuilder.DropColumn(
                name: "OtherTitleInformation",
                table: "Books");

            migrationBuilder.DropColumn(
                name: "SeriesTitle",
                table: "Books");

            migrationBuilder.DropColumn(
                name: "ShelfLocation",
                table: "Books");

            migrationBuilder.DropColumn(
                name: "VolumeNumber",
                table: "Books");

            migrationBuilder.DropColumn(
                name: "VolumeTitle",
                table: "Books");
        }
    }
}
