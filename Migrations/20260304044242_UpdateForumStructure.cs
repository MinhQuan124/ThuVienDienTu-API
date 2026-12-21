using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ThuVienDienTuApi.Migrations
{
    /// <inheritdoc />
    public partial class UpdateForumStructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ForumCategories_ForumCategories_ParentId",
                table: "ForumCategories");

            migrationBuilder.DropForeignKey(
                name: "FK_ForumPosts_ForumPosts_ParentId",
                table: "ForumPosts");

            migrationBuilder.DropIndex(
                name: "IX_ForumReports_PostId",
                table: "ForumReports");

            migrationBuilder.AddColumn<DateTime>(
                name: "LastActivityAt",
                table: "ForumTopics",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "ForumTags",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<bool>(
                name: "IsTopicStarter",
                table: "ForumPosts",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "ForumPosts",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_CreatedAt",
                table: "Notifications",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ForumTopics_CategoryId_CreatedAt",
                table: "ForumTopics",
                columns: new[] { "CategoryId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ForumTopics_IsPinned_CreatedAt",
                table: "ForumTopics",
                columns: new[] { "IsPinned", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ForumTags_Name",
                table: "ForumTags",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForumReports_PostId_UserId",
                table: "ForumReports",
                columns: new[] { "PostId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ForumPosts_TopicId_CreatedAt",
                table: "ForumPosts",
                columns: new[] { "TopicId", "CreatedAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_ForumCategories_ForumCategories_ParentId",
                table: "ForumCategories",
                column: "ParentId",
                principalTable: "ForumCategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ForumPosts_ForumPosts_ParentId",
                table: "ForumPosts",
                column: "ParentId",
                principalTable: "ForumPosts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ForumCategories_ForumCategories_ParentId",
                table: "ForumCategories");

            migrationBuilder.DropForeignKey(
                name: "FK_ForumPosts_ForumPosts_ParentId",
                table: "ForumPosts");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_CreatedAt",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_ForumTopics_CategoryId_CreatedAt",
                table: "ForumTopics");

            migrationBuilder.DropIndex(
                name: "IX_ForumTopics_IsPinned_CreatedAt",
                table: "ForumTopics");

            migrationBuilder.DropIndex(
                name: "IX_ForumTags_Name",
                table: "ForumTags");

            migrationBuilder.DropIndex(
                name: "IX_ForumReports_PostId_UserId",
                table: "ForumReports");

            migrationBuilder.DropIndex(
                name: "IX_ForumPosts_TopicId_CreatedAt",
                table: "ForumPosts");

            migrationBuilder.DropColumn(
                name: "LastActivityAt",
                table: "ForumTopics");

            migrationBuilder.DropColumn(
                name: "IsTopicStarter",
                table: "ForumPosts");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "ForumPosts");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "ForumTags",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.CreateIndex(
                name: "IX_ForumReports_PostId",
                table: "ForumReports",
                column: "PostId");

            migrationBuilder.AddForeignKey(
                name: "FK_ForumCategories_ForumCategories_ParentId",
                table: "ForumCategories",
                column: "ParentId",
                principalTable: "ForumCategories",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_ForumPosts_ForumPosts_ParentId",
                table: "ForumPosts",
                column: "ParentId",
                principalTable: "ForumPosts",
                principalColumn: "Id");
        }
    }
}
