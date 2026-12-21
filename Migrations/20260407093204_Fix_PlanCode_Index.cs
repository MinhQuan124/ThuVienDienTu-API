using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ThuVienDienTuApi.Migrations
{
    public partial class Fix_PlanCode_Index : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // bỏ unique index cũ
            migrationBuilder.DropIndex(
                name: "IX_UserMemberships_UserId",
                table: "UserMemberships");

            // xoá CurrentMembershipId (1-1 relation cũ)
            migrationBuilder.DropColumn(
                name: "CurrentMembershipId",
                table: "Users");

            /*
            =====================
            ALTER MembershipPlan
            =====================
            */

            migrationBuilder.AlterColumn<string>(
                name: "Type",
                table: "MembershipPlans",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "MembershipPlans",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false);

            /*
            =====================
            INDEX UserMembership
            =====================
            */

            migrationBuilder.CreateIndex(
                name: "IX_UserMemberships_UserId",
                table: "UserMemberships",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_UserMemberships_IsActive",
                table: "UserMemberships",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_UserMemberships_ExpireDate",
                table: "UserMemberships",
                column: "ExpireDate");

            migrationBuilder.CreateIndex(
                name: "IX_UserMemberships_UserId_IsActive",
                table: "UserMemberships",
                columns: new[] { "UserId", "IsActive" });

            /*
            =====================
            INDEX MembershipPlan
            =====================
            */

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPlans_PlanCode",
                table: "MembershipPlans",
                column: "PlanCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPlans_IsActive",
                table: "MembershipPlans",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPlans_Type",
                table: "MembershipPlans",
                column: "Type");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPlans_SortOrder",
                table: "MembershipPlans",
                column: "SortOrder");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // rollback index
            migrationBuilder.DropIndex(
                name: "IX_UserMemberships_UserId",
                table: "UserMemberships");

            migrationBuilder.DropIndex(
                name: "IX_UserMemberships_IsActive",
                table: "UserMemberships");

            migrationBuilder.DropIndex(
                name: "IX_UserMemberships_ExpireDate",
                table: "UserMemberships");

            migrationBuilder.DropIndex(
                name: "IX_UserMemberships_UserId_IsActive",
                table: "UserMemberships");

            migrationBuilder.DropIndex(
                name: "IX_MembershipPlans_PlanCode",
                table: "MembershipPlans");

            migrationBuilder.DropIndex(
                name: "IX_MembershipPlans_IsActive",
                table: "MembershipPlans");

            migrationBuilder.DropIndex(
                name: "IX_MembershipPlans_Type",
                table: "MembershipPlans");

            migrationBuilder.DropIndex(
                name: "IX_MembershipPlans_SortOrder",
                table: "MembershipPlans");

            // restore column cũ nếu rollback
            migrationBuilder.AddColumn<string>(
                name: "CurrentMembershipId",
                table: "Users",
                type: "nvarchar(max)",
                nullable: true);

            // restore unique index cũ
            migrationBuilder.CreateIndex(
                name: "IX_UserMemberships_UserId",
                table: "UserMemberships",
                column: "UserId",
                unique: true);
        }
    }
}