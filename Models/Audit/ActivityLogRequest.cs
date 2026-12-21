
namespace ThuVienDienTuApi.Models.Audit
{
    /// <summary>
    /// Dữ liệu đầu vào khi ghi nhật ký hoạt động.
    /// </summary>
    public class ActivityLogRequest
    {
        // Thông tin người thực hiện
        public string? UserId { get; set; }

        public string? UserName { get; set; }

        public string? FullName { get; set; }

        public string? UserRole { get; set; }

        // Thông tin hành động
        public string Action { get; set; } = string.Empty;

        public string Module { get; set; } = string.Empty;

        public string? Description { get; set; }

        // Đối tượng bị tác động
        public string? EntityType { get; set; }

        public string? EntityId { get; set; }

        public string? EntityName { get; set; }

        // Dữ liệu trước và sau khi thay đổi
        public object? OldValues { get; set; }

        public object? NewValues { get; set; }

        // Kết quả thực hiện
        public bool IsSuccess { get; set; } = true;

        public string? ErrorMessage { get; set; }
    }
}
