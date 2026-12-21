using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ThuVienDienTuApi.Migrations
{
    /// <inheritdoc />
    public partial class AddMarc21System : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MarcRecords",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    BookId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Tag = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Indicator1 = table.Column<string>(type: "nvarchar(1)", maxLength: 1, nullable: true),
                    Indicator2 = table.Column<string>(type: "nvarchar(1)", maxLength: 1, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarcRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MarcRecords_Books_BookId",
                        column: x => x.BookId,
                        principalTable: "Books",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MarcSubfields",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    MarcRecordId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(1)", maxLength: 1, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarcSubfields", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MarcSubfields_MarcRecords_MarcRecordId",
                        column: x => x.MarcRecordId,
                        principalTable: "MarcRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MarcRecords_BookId",
                table: "MarcRecords",
                column: "BookId");

            migrationBuilder.CreateIndex(
                name: "IX_MarcRecords_Tag",
                table: "MarcRecords",
                column: "Tag");

            migrationBuilder.CreateIndex(
                name: "IX_MarcSubfields_Code",
                table: "MarcSubfields",
                column: "Code");

            migrationBuilder.CreateIndex(
                name: "IX_MarcSubfields_MarcRecordId",
                table: "MarcSubfields",
                column: "MarcRecordId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MarcSubfields");

            migrationBuilder.DropTable(
                name: "MarcRecords");
        }
    }
}
