using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ThuVienDienTuApi.Migrations
{
    /// <inheritdoc />
    public partial class UpdatePaymentSystem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "RawPayload",
                table: "PaymentTransactions",
                newName: "ProviderResponse");

            migrationBuilder.RenameColumn(
                name: "Gateway",
                table: "PaymentTransactions",
                newName: "ProviderName");

            migrationBuilder.AlterColumn<string>(
                name: "Gateway",
                table: "TopupOrders",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50,
                oldNullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BonusCoin",
                table: "TopupOrders",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ProviderName",
                table: "TopupOrders",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProviderReference",
                table: "TopupOrders",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProviderResponse",
                table: "TopupOrders",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProviderTransactionId",
                table: "TopupOrders",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QrImageUrl",
                table: "TopupOrders",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BonusCoin",
                table: "TopupOrders");

            migrationBuilder.DropColumn(
                name: "ProviderName",
                table: "TopupOrders");

            migrationBuilder.DropColumn(
                name: "ProviderReference",
                table: "TopupOrders");

            migrationBuilder.DropColumn(
                name: "ProviderResponse",
                table: "TopupOrders");

            migrationBuilder.DropColumn(
                name: "ProviderTransactionId",
                table: "TopupOrders");

            migrationBuilder.DropColumn(
                name: "QrImageUrl",
                table: "TopupOrders");

            migrationBuilder.RenameColumn(
                name: "ProviderResponse",
                table: "PaymentTransactions",
                newName: "RawPayload");

            migrationBuilder.RenameColumn(
                name: "ProviderName",
                table: "PaymentTransactions",
                newName: "Gateway");

            migrationBuilder.AlterColumn<string>(
                name: "Gateway",
                table: "TopupOrders",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);
        }
    }
}
