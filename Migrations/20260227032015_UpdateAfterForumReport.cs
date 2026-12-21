using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ThuVienDienTuApi.Migrations
{
    /// <inheritdoc />
    public partial class UpdateAfterForumReport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ForumReport_ForumPosts_PostId",
                table: "ForumReport");

            migrationBuilder.DropForeignKey(
                name: "FK_ForumReport_Users_UserId",
                table: "ForumReport");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ForumReport",
                table: "ForumReport");

            migrationBuilder.RenameTable(
                name: "ForumReport",
                newName: "ForumReports");

            migrationBuilder.RenameIndex(
                name: "IX_ForumReport_UserId",
                table: "ForumReports",
                newName: "IX_ForumReports_UserId");

            migrationBuilder.RenameIndex(
                name: "IX_ForumReport_PostId",
                table: "ForumReports",
                newName: "IX_ForumReports_PostId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ForumReports",
                table: "ForumReports",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_ForumReports_ForumPosts_PostId",
                table: "ForumReports",
                column: "PostId",
                principalTable: "ForumPosts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ForumReports_Users_UserId",
                table: "ForumReports",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ForumReports_ForumPosts_PostId",
                table: "ForumReports");

            migrationBuilder.DropForeignKey(
                name: "FK_ForumReports_Users_UserId",
                table: "ForumReports");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ForumReports",
                table: "ForumReports");

            migrationBuilder.RenameTable(
                name: "ForumReports",
                newName: "ForumReport");

            migrationBuilder.RenameIndex(
                name: "IX_ForumReports_UserId",
                table: "ForumReport",
                newName: "IX_ForumReport_UserId");

            migrationBuilder.RenameIndex(
                name: "IX_ForumReports_PostId",
                table: "ForumReport",
                newName: "IX_ForumReport_PostId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ForumReport",
                table: "ForumReport",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_ForumReport_ForumPosts_PostId",
                table: "ForumReport",
                column: "PostId",
                principalTable: "ForumPosts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ForumReport_Users_UserId",
                table: "ForumReport",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
