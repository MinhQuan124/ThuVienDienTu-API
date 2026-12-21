using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ThuVienDienTuApi.Migrations
{
    /// <inheritdoc />
    public partial class AddNotificationBatchAndRecipientType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ============================================================
            // 1. Thêm BatchId ở dạng nullable trước
            //    để không phá dữ liệu Notifications hiện có.
            // ============================================================
            migrationBuilder.AddColumn<string>(
                name: "BatchId",
                table: "Notifications",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            // ============================================================
            // 2. Thêm RecipientType ở dạng nullable trước
            // ============================================================
            migrationBuilder.AddColumn<string>(
                name: "RecipientType",
                table: "Notifications",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            // ============================================================
            // 3. Backfill dữ liệu cũ
            //
            // Mỗi notification cũ được coi là một batch riêng.
            // Dùng Id của notification làm BatchId để không gom tất cả
            // notification cũ vào cùng một batch.
            //
            // Notification cũ được mặc định là gửi cho bạn đọc.
            // ============================================================
            migrationBuilder.Sql(
                """
                UPDATE [Notifications]
                SET [BatchId] = CONVERT(nvarchar(100), [Id])
                WHERE [BatchId] IS NULL OR [BatchId] = '';
                """);

            migrationBuilder.Sql(
                """
                UPDATE [Notifications]
                SET [RecipientType] = N'reader'
                WHERE [RecipientType] IS NULL OR [RecipientType] = '';
                """);

            // ============================================================
            // 4. Sau khi dữ liệu cũ đã được backfill,
            //    chuyển 2 cột thành NOT NULL.
            // ============================================================
            migrationBuilder.AlterColumn<string>(
                name: "BatchId",
                table: "Notifications",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "RecipientType",
                table: "Notifications",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            // ============================================================
            // 5. Tạo index cho BatchId
            //
            // Dùng để:
            // - xem chi tiết một lần gửi
            // - sửa toàn bộ notification trong batch
            // - xóa/ẩn toàn bộ notification trong batch
            // ============================================================
            migrationBuilder.CreateIndex(
                name: "IX_Notifications_BatchId",
                table: "Notifications",
                column: "BatchId");

            // ============================================================
            // 6. KHÔNG thay đổi UserId.
            //
            // UserId hiện tại là nvarchar(450), đồng bộ với Users.Id.
            // Vì vậy không AlterColumn UserId ở migration này.
            // ============================================================
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // ============================================================
            // 1. Xóa index BatchId
            // ============================================================
            migrationBuilder.DropIndex(
                name: "IX_Notifications_BatchId",
                table: "Notifications");

            // ============================================================
            // 2. Xóa RecipientType
            // ============================================================
            migrationBuilder.DropColumn(
                name: "RecipientType",
                table: "Notifications");

            // ============================================================
            // 3. Xóa BatchId
            // ============================================================
            migrationBuilder.DropColumn(
                name: "BatchId",
                table: "Notifications");

            // ============================================================
            // 4. KHÔNG cần restore UserId vì migration Up không thay đổi
            //    UserId.
            // ============================================================
        }
    }
}