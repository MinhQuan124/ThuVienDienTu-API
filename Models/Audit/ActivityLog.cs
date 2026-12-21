
using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models.Audit
{
    /// <summary>
    /// Nhật ký hoạt động của cán bộ và bạn đọc.
    /// Dữ liệu chỉ được ghi thêm, không chỉnh sửa tùy tiện.
    /// </summary>
    public class ActivityLog
    {
        [Key]
        public long Id { get; set; }

        // Người thực hiện
        [StringLength(450)]
        public string? UserId { get; set; }

        [StringLength(255)]
        public string? UserName { get; set; }

        [StringLength(200)]
        public string? FullName { get; set; }

        // Vai trò tại thời điểm thực hiện
        [StringLength(50)]
        public string? UserRole { get; set; }

        // Nhóm đối tượng: Staff, Reader, Admin
        [StringLength(50)]
        public string? UserType { get; set; }

        // Thông tin hành động
        [Required]
        [StringLength(100)]
        public string Action { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string Module { get; set; } = string.Empty;

        [StringLength(1000)]
        public string? Description { get; set; }

        // Đối tượng dữ liệu bị tác động
        [StringLength(100)]
        public string? EntityType { get; set; }

        [StringLength(450)]
        public string? EntityId { get; set; }

        [StringLength(255)]
        public string? EntityName { get; set; }

        // Dữ liệu trước và sau thay đổi (JSON)
        public string? OldValues { get; set; }

        public string? NewValues { get; set; }

        // Thông tin truy cập
        [StringLength(100)]
        public string? IpAddress { get; set; }

        [StringLength(500)]
        public string? UserAgent { get; set; }

        [StringLength(500)]
        public string? RequestPath { get; set; }

        [StringLength(10)]
        public string? HttpMethod { get; set; }

        // Kết quả
        public bool IsSuccess { get; set; } = true;

        [StringLength(1000)]
        public string? ErrorMessage { get; set; }

        // Mã truy vết yêu cầu
        [StringLength(100)]
        public string? CorrelationId { get; set; }

        // Thời gian ghi nhật ký (UTC)
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
