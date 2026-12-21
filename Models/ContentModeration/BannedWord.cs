using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ThuVienDienTuApi.Models.ContentModeration
{
    /// <summary>
    /// Lưu từ hoặc cụm từ không phù hợp cần kiểm duyệt trong hệ thống.
    /// </summary>
    [Table("BannedWords")]
    public class BannedWord
    {
        /// <summary>
        /// Khóa chính tự tăng.
        /// </summary>
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        /// <summary>
        /// Từ hoặc cụm từ cần kiểm duyệt.
        /// </summary>
        [Required(ErrorMessage = "Vui lòng nhập từ ngữ cần kiểm duyệt.")]
        [StringLength(
            200,
            MinimumLength = 1,
            ErrorMessage = "Từ ngữ kiểm duyệt không được vượt quá 200 ký tự.")]
        public string Word { get; set; } = string.Empty;

        /// <summary>
        /// Chuỗi chuẩn hóa phục vụ kiểm tra trùng lặp.
        /// Có thể chuẩn hóa chữ hoa/thường và dấu tiếng Việt
        /// trước khi lưu vào thuộc tính này.
        /// </summary>
        [Required]
        [StringLength(200)]
        public string NormalizedWord { get; set; } = string.Empty;

        /// <summary>
        /// Trạng thái áp dụng kiểm duyệt.
        /// false: ngừng áp dụng nhưng vẫn giữ dữ liệu.
        /// </summary>
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// Thời điểm tạo bản ghi theo UTC.
        /// </summary>
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Tài khoản tạo bản ghi.
        /// </summary>
        [StringLength(450)]
        public string? CreatedBy { get; set; }

        /// <summary>
        /// Thời điểm cập nhật gần nhất theo UTC.
        /// </summary>
        public DateTime? UpdatedAt { get; set; }

        /// <summary>
        /// Tài khoản cập nhật gần nhất.
        /// </summary>
        [StringLength(450)]
        public string? UpdatedBy { get; set; }
    }
}