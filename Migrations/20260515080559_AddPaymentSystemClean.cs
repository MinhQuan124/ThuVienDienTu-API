using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ThuVienDienTuApi.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentSystemClean : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            /*
            =====================================
            PAYMENT SETTINGS
            =====================================
            */

            migrationBuilder.CreateTable(
                name: "PaymentSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false),

                    BankName = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false),

                    BankCode = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false),

                    BankBin = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: false),

                    AccountNumber = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false),

                    AccountName = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: false),

                    QrTemplate = table.Column<string>(
                        type: "nvarchar(max)",
                        nullable: true),

                    IsEnabled = table.Column<bool>(
                        type: "bit",
                        nullable: false),

                    Priority = table.Column<int>(
                        type: "int",
                        nullable: false),

                    CassoWebhookSecret = table.Column<string>(
                        type: "nvarchar(max)",
                        nullable: true),

                    TransferNote = table.Column<string>(
                        type: "nvarchar(max)",
                        nullable: true),

                    CreatedAt = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: false),

                    UpdatedAt = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: false),

                    IsDeleted = table.Column<bool>(
                        type: "bit",
                        nullable: false),

                    DeletedAt = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey(
                        "PK_PaymentSettings",
                        x => x.Id);
                });

            /*
            =====================================
            PAYMENT TRANSACTIONS
            =====================================
            */

            migrationBuilder.CreateTable(
                name: "PaymentTransactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false),

                    BankTransactionId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: false),

                    Gateway = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false),

                    BankCode = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true),

                    OrderCode = table.Column<string>(
                        type: "nvarchar(450)",
                        nullable: false),

                    Amount = table.Column<int>(
                        type: "int",
                        nullable: false),

                    RawPayload = table.Column<string>(
                        type: "nvarchar(max)",
                        nullable: false),

                    Status = table.Column<string>(
                        type: "nvarchar(450)",
                        nullable: false),

                    IsProcessed = table.Column<bool>(
                        type: "bit",
                        nullable: false),

                    CreatedAt = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: false),

                    ProcessedAt = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey(
                        "PK_PaymentTransactions",
                        x => x.Id);
                });

            /*
            =====================================
            TOPUP ORDERS
            =====================================
            */

            migrationBuilder.CreateTable(
                name: "TopupOrders",
                columns: table => new
                {
                    Id = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false),

                    OrderCode = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false),

                    UserId = table.Column<string>(
                        type: "nvarchar(450)",
                        nullable: false),

                    Amount = table.Column<int>(
                        type: "int",
                        nullable: false),

                    CoinAmount = table.Column<int>(
                        type: "int",
                        nullable: false),

                    Status = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false),

                    Gateway = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true),

                    BankCode = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true),

                    BankTransactionId = table.Column<string>(
                        type: "nvarchar(255)",
                        maxLength: 255,
                        nullable: true),

                    QrContent = table.Column<string>(
                        type: "nvarchar(max)",
                        nullable: true),

                    Note = table.Column<string>(
                        type: "nvarchar(max)",
                        nullable: true),

                    CreatedAt = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: false),

                    ExpiredAt = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: true),

                    PaidAt = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: true),

                    CreditedAt = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey(
                        "PK_TopupOrders",
                        x => x.Id);

                    table.ForeignKey(
                        name: "FK_TopupOrders_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            /*
            =====================================
            PAYMENT QUEUES
            =====================================
            */

            migrationBuilder.CreateTable(
                name: "PaymentQueues",
                columns: table => new
                {
                    Id = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false),

                    PaymentTransactionId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false),

                    OrderCode = table.Column<string>(
                        type: "nvarchar(max)",
                        nullable: false),

                    Status = table.Column<string>(
                        type: "nvarchar(450)",
                        nullable: false),

                    RetryCount = table.Column<int>(
                        type: "int",
                        nullable: false),

                    LastError = table.Column<string>(
                        type: "nvarchar(max)",
                        nullable: true),

                    IsLocked = table.Column<bool>(
                        type: "bit",
                        nullable: false),

                    LockedAt = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: true),

                    CreatedAt = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: false),

                    ProcessedAt = table.Column<DateTime>(
                        type: "datetime2",
                        nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey(
                        "PK_PaymentQueues",
                        x => x.Id);

                    table.ForeignKey(
                        name:
                        "FK_PaymentQueues_PaymentTransactions_PaymentTransactionId",
                        column: x => x.PaymentTransactionId,
                        principalTable: "PaymentTransactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            /*
            =====================================
            INDEXES
            =====================================
            */

            migrationBuilder.CreateIndex(
                name: "IX_PaymentQueues_CreatedAt",
                table: "PaymentQueues",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentQueues_IsLocked",
                table: "PaymentQueues",
                column: "IsLocked");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentQueues_PaymentTransactionId",
                table: "PaymentQueues",
                column: "PaymentTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentQueues_Status",
                table: "PaymentQueues",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentSettings_IsEnabled",
                table: "PaymentSettings",
                column: "IsEnabled");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentSettings_Priority",
                table: "PaymentSettings",
                column: "Priority");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_BankTransactionId",
                table: "PaymentTransactions",
                column: "BankTransactionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_OrderCode",
                table: "PaymentTransactions",
                column: "OrderCode");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_Status",
                table: "PaymentTransactions",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_TopupOrders_OrderCode",
                table: "TopupOrders",
                column: "OrderCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TopupOrders_Status",
                table: "TopupOrders",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_TopupOrders_UserId",
                table: "TopupOrders",
                column: "UserId");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PaymentQueues");

            migrationBuilder.DropTable(
                name: "PaymentSettings");

            migrationBuilder.DropTable(
                name: "TopupOrders");

            migrationBuilder.DropTable(
                name: "PaymentTransactions");
        }
    }
}
