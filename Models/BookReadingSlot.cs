
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ThuVienDienTuApi.Models
{
    /// <summary>
    /// Mã đọc nội bộ được cấp riêng cho từng đầu sách.
    /// Mỗi mã chỉ được sử dụng bởi một phiên đọc tại một thời điểm.
    /// </summary>
    public class BookReadingSlot
    {
        // ĐỊNH DANH
        public long Id { get; set; }

        /// <summary>
        /// Mã đọc tự động, ví dụ: BK-ABC123-0001.
        /// </summary>
        [Required]
        [MaxLength(100)]
        public string Code { get; set; } = string.Empty;

        // SÁCH SỞ HỮU MÃ
        [Required]
        [MaxLength(450)]
        public string BookId { get; set; } = string.Empty;

        [ForeignKey(nameof(BookId))]
        public Book? Book { get; set; }

        // PHIÊN ĐỌC ĐANG SỬ DỤNG MÃ
        /// <summary>
        /// Liên kết đến phiên đọc cụ thể.
        /// Null khi mã chưa được cấp hoặc phiên cũ chưa được liên kết.
        /// </summary>
        public Guid? UserBookReadId { get; set; }

        [ForeignKey(nameof(UserBookReadId))]
        public UserBookRead? UserBookRead { get; set; }

        // TRẠNG THÁI SỬ DỤNG
        public bool IsOccupied { get; set; } = false;

        [MaxLength(450)]
        public string? UserId { get; set; }

        public DateTime? AssignedAt { get; set; }

        public DateTime? ReleasedAt { get; set; }

        // THÔNG TIN HỆ THỐNG
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAt { get; set; }
    }
}
