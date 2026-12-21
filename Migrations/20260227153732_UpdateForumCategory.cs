using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ThuVienDienTuApi.Migrations
{
    /// <inheritdoc />
    public partial class UpdateForumCategory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LikeCount",
                table: "ForumTopics",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ReplyCount",
                table: "ForumTopics",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "ForumCategories",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "ForumCategories",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsHidden",
                table: "ForumCategories",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsLocked",
                table: "ForumCategories",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ParentId",
                table: "ForumCategories",
                type: "nvarchar(450)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForumCategories_ParentId",
                table: "ForumCategories",
                column: "ParentId");

            migrationBuilder.AddForeignKey(
                name: "FK_ForumCategories_ForumCategories_ParentId",
                table: "ForumCategories",
                column: "ParentId",
                principalTable: "ForumCategories",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ForumCategories_ForumCategories_ParentId",
                table: "ForumCategories");

            migrationBuilder.DropIndex(
                name: "IX_ForumCategories_ParentId",
                table: "ForumCategories");

            migrationBuilder.DropColumn(
                name: "LikeCount",
                table: "ForumTopics");

            migrationBuilder.DropColumn(
                name: "ReplyCount",
                table: "ForumTopics");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "ForumCategories");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "ForumCategories");

            migrationBuilder.DropColumn(
                name: "IsHidden",
                table: "ForumCategories");

            migrationBuilder.DropColumn(
                name: "IsLocked",
                table: "ForumCategories");

            migrationBuilder.DropColumn(
                name: "ParentId",
                table: "ForumCategories");
        }
    }
}
