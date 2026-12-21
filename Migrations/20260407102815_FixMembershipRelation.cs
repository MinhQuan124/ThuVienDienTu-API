using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ThuVienDienTuApi.Migrations
{
    public partial class FixMembershipRelation : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {

            // chỉ giữ phần index MembershipPlans nếu bạn thật sự muốn xóa index

            migrationBuilder.DropIndex(
                name: "IX_MembershipPlans_IsActive",
                table: "MembershipPlans");

            migrationBuilder.DropIndex(
                name: "IX_MembershipPlans_PlanCode",
                table: "MembershipPlans");

            migrationBuilder.DropIndex(
                name: "IX_MembershipPlans_SortOrder",
                table: "MembershipPlans");

            migrationBuilder.DropIndex(
                name: "IX_MembershipPlans_Type",
                table: "MembershipPlans");

        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPlans_IsActive",
                table: "MembershipPlans",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPlans_PlanCode",
                table: "MembershipPlans",
                column: "PlanCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPlans_SortOrder",
                table: "MembershipPlans",
                column: "SortOrder");

            migrationBuilder.CreateIndex(
                name: "IX_MembershipPlans_Type",
                table: "MembershipPlans",
                column: "Type");

        }
    }
}