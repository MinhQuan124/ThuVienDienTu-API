using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ThuVienDienTuApi.Migrations
{
    /// <inheritdoc />
    public partial class AddUserBookReadIdToBookReadingSlot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "UserBookReadId",
                table: "BookReadingSlots",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_BookReadingSlots_UserBookReadId",
                table: "BookReadingSlots",
                column: "UserBookReadId");

            migrationBuilder.AddForeignKey(
                name: "FK_BookReadingSlots_UserBookReads_UserBookReadId",
                table: "BookReadingSlots",
                column: "UserBookReadId",
                principalTable: "UserBookReads",
                principalColumn: "Id",
               onDelete: ReferentialAction.NoAction);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BookReadingSlots_UserBookReads_UserBookReadId",
                table: "BookReadingSlots");

            migrationBuilder.DropIndex(
                name: "IX_BookReadingSlots_UserBookReadId",
                table: "BookReadingSlots");

            migrationBuilder.DropColumn(
                name: "UserBookReadId",
                table: "BookReadingSlots");
        }
    }
}
