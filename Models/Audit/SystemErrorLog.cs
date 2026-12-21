
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ThuVienDienTuApi.Models.Audit
{
    /// <summary>
    /// Nhật ký lỗi kỹ thuật phát sinh trong hệ thống.
    /// Chỉ dành cho quản trị viên và nhân sự kỹ thuật có quyền truy cập.
    /// </summary>
    public class SystemErrorLog
    {
        public long Id { get; set; }

        /// <summary>
        /// Thời điểm phát sinh lỗi (UTC).
        /// </summary>
        public DateTime OccurredAt { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Mức độ lỗi: Warning, Error, Critical.
        /// </summary>
        [Required]
        [StringLength(20)]
        public string Level { get; set; } = "Error";

        /// <summary>
        /// Nhóm lỗi: API, Database, File, Security...
        /// </summary>
        [Required]
        [StringLength(100)]
        public string Category { get; set; } = "System";

        /// <summary>
        /// Thành phần hoặc vị trí phát sinh lỗi.
        /// </summary>
        [StringLength(200)]
        public string? Source { get; set; }

        /// <summary>
        /// Nội dung lỗi ngắn gọn.
        /// </summary>
        [Required]
        [StringLength(2000)]
        public string Message { get; set; } = string.Empty;

        /// <summary>
        /// Tên kiểu exception.
        /// </summary>
        [StringLength(300)]
        public string? ExceptionType { get; set; }

        /// <summary>
        /// Chi tiết exception và stack trace.
        /// Có thể dài nên sử dụng nvarchar(max).
        /// </summary>
        [Column(TypeName = "nvarchar(max)")]
        public string? StackTrace { get; set; }

        /// <summary>
        /// Đường dẫn request phát sinh lỗi.
        /// </summary>
        [StringLength(500)]
        public string? RequestPath { get; set; }

        [StringLength(20)]
        public string? HttpMethod { get; set; }

        /// <summary>
        /// ID tài khoản phát sinh lỗi, nếu xác định được.
        /// </summary>
        [StringLength(450)]
        public string? UserId { get; set; }

        [StringLength(150)]
        public string? UserName { get; set; }

        [StringLength(100)]
        public string? IpAddress { get; set; }

        /// <summary>
        /// Mã định danh request để đối chiếu log.
        /// </summary>
        [StringLength(100)]
        public string? CorrelationId { get; set; }

        /// <summary>
        /// Trạng thái xử lý lỗi.
        /// </summary>
        public bool IsResolved { get; set; } = false;

        /// <summary>
        /// Thời điểm đánh dấu đã xử lý (UTC).
        /// </summary>
        public DateTime? ResolvedAt { get; set; }

        /// <summary>
        /// ID người thực hiện xử lý.
        /// </summary>
        [StringLength(450)]
        public string? ResolvedBy { get; set; }

        /// <summary>
        /// Ghi chú hướng xử lý.
        /// </summary>
        [StringLength(2000)]
        public string? ResolutionNote { get; set; }
    }
}
