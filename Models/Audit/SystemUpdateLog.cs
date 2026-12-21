
using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models.Audit
{
    /// <summary>
    /// Nhật ký ghi nhận các lần cập nhật, triển khai hệ thống.
    /// Được quản trị viên nhập thủ công sau mỗi lần triển khai.
    /// </summary>
    public class SystemUpdateLog
    {
        public long Id { get; set; }

        // Phiên bản cập nhật
        [Required]
        [StringLength(100)]
        public string Version { get; set; } = string.Empty;

        // Tiêu đề lần cập nhật
        [Required]
        [StringLength(250)]
        public string Title { get; set; } = string.Empty;

        // Nhóm cập nhật: Backend, Frontend, Database, UI...
        [Required]
        [StringLength(100)]
        public string Category { get; set; } = string.Empty;

        // Nội dung mô tả thay đổi
        [Required]
        [StringLength(5000)]
        public string Description { get; set; } = string.Empty;

        // Danh sách chức năng hoặc tệp đã cập nhật
        public string? ChangedItems { get; set; }

        // Ngày giờ triển khai (UTC)
        public DateTime DeployedAt { get; set; } = DateTime.UtcNow;

        // Người thực hiện
        [StringLength(450)]
        public string? DeployedBy { get; set; }

        [StringLength(150)]
        public string? DeployedByName { get; set; }

        // Kết quả triển khai
        [Required]
        [StringLength(30)]
        public string Status { get; set; } = "Success";

        // Ghi chú thêm
        [StringLength(2000)]
        public string? Notes { get; set; }

        // Thời điểm tạo bản ghi
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
