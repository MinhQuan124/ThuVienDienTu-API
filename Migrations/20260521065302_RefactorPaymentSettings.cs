using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ThuVienDienTuApi.Migrations
{
    /// <inheritdoc />
    public partial class RefactorPaymentSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "CassoWebhookSecret",
                table: "PaymentSettings",
                newName: "ProviderName");

            migrationBuilder.AddColumn<string>(
                name: "ApiBaseUrl",
                table: "PaymentSettings",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ApiKey",
                table: "PaymentSettings",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ApiTimeoutSeconds",
                table: "PaymentSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "EnableAutoCredit",
                table: "PaymentSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "EnableBackgroundChecking",
                table: "PaymentSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "PollingIntervalSeconds",
                table: "PaymentSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ApiBaseUrl",
                table: "PaymentSettings");

            migrationBuilder.DropColumn(
                name: "ApiKey",
                table: "PaymentSettings");

            migrationBuilder.DropColumn(
                name: "ApiTimeoutSeconds",
                table: "PaymentSettings");

            migrationBuilder.DropColumn(
                name: "EnableAutoCredit",
                table: "PaymentSettings");

            migrationBuilder.DropColumn(
                name: "EnableBackgroundChecking",
                table: "PaymentSettings");

            migrationBuilder.DropColumn(
                name: "PollingIntervalSeconds",
                table: "PaymentSettings");

            migrationBuilder.RenameColumn(
                name: "ProviderName",
                table: "PaymentSettings",
                newName: "CassoWebhookSecret");
        }
    }
}
