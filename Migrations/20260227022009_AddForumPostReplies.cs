using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ThuVienDienTuApi.Migrations
{
    /// <inheritdoc />
    public partial class AddForumPostReplies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ParentId",
                table: "ForumPosts",
                type: "nvarchar(450)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForumPosts_ParentId",
                table: "ForumPosts",
                column: "ParentId");

            migrationBuilder.AddForeignKey(
                name: "FK_ForumPosts_ForumPosts_ParentId",
                table: "ForumPosts",
                column: "ParentId",
                principalTable: "ForumPosts",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ForumPosts_ForumPosts_ParentId",
                table: "ForumPosts");

            migrationBuilder.DropIndex(
                name: "IX_ForumPosts_ParentId",
                table: "ForumPosts");

            migrationBuilder.DropColumn(
                name: "ParentId",
                table: "ForumPosts");
        }
    }
}
