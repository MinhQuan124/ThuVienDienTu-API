using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ThuVienDienTuApi.Migrations
{
    /// <inheritdoc />
    public partial class OptimizeForumCategory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ForumCategories_ParentId",
                table: "ForumCategories");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "ForumCategories",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "ForumCategories",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForumCategories_IsDeleted_IsHidden",
                table: "ForumCategories",
                columns: new[] { "IsDeleted", "IsHidden" });

            migrationBuilder.CreateIndex(
                name: "IX_ForumCategories_ParentId_Order",
                table: "ForumCategories",
                columns: new[] { "ParentId", "Order" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ForumCategories_IsDeleted_IsHidden",
                table: "ForumCategories");

            migrationBuilder.DropIndex(
                name: "IX_ForumCategories_ParentId_Order",
                table: "ForumCategories");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "ForumCategories",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "ForumCategories",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(500)",
                oldMaxLength: 500,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForumCategories_ParentId",
                table: "ForumCategories",
                column: "ParentId");
        }
    }
}
