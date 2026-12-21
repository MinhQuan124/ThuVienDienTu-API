using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models.ViewModels.Notifications
{
    /// <summary>
    /// ViewModel dùng để tạo thông báo hệ thống từ trang quản trị.
    /// </summary>
    public class CreateNotificationVm
    {
        // =========================================================
        // ĐỐI TƯỢNG NHẬN
        // =========================================================

        /// <summary>
        /// Đối tượng nhận thông báo.
        ///
        /// reader     = Bạn đọc
        /// staff      = Cán bộ thư viện
        /// admin      = Quản trị viên
        /// all        = Bạn đọc + Cán bộ
        /// individual = Một người cụ thể
        /// </summary>
        [Required(ErrorMessage = "Vui lòng chọn đối tượng nhận.")]
        [MaxLength(20)]
        public string RecipientType { get; set; } = "reader";


        // =========================================================
        // THÔNG TIN THÔNG BÁO
        // =========================================================

        /// <summary>
        /// Loại thông báo.
        /// Ví dụ: SYSTEM, LIBRARY, BOOK, EVENT, STAFF...
        /// </summary>
        [Required]
        [MaxLength(50)]
        public string Type { get; set; } = "SYSTEM";


        /// <summary>
        /// Tiêu đề thông báo.
        /// </summary>
        [Required(ErrorMessage = "Vui lòng nhập tiêu đề thông báo.")]
        [MaxLength(200, ErrorMessage = "Tiêu đề không được vượt quá 200 ký tự.")]
        public string Title { get; set; } = string.Empty;


        /// <summary>
        /// Nội dung thông báo.
        /// </summary>
        [Required(ErrorMessage = "Vui lòng nhập nội dung thông báo.")]
        [MaxLength(1000, ErrorMessage = "Nội dung không được vượt quá 1000 ký tự.")]
        public string Content { get; set; } = string.Empty;


        /// <summary>
        /// Đường dẫn khi người dùng bấm vào thông báo.
        /// Có thể để trống nếu thông báo không dẫn tới trang nào.
        /// </summary>
        [MaxLength(1000, ErrorMessage = "Đường dẫn không được vượt quá 1000 ký tự.")]
        public string? Url { get; set; }


        /// <summary>
        /// Mức độ ưu tiên của thông báo.
        ///
        /// 0 = Thấp
        /// 1 = Bình thường
        /// 2 = Cao
        /// 3 = Khẩn cấp
        /// </summary>
        [Range(
            0,
            3,
            ErrorMessage = "Mức độ ưu tiên không hợp lệ.")]
        public int Priority { get; set; } = 1;


        // =========================================================
        // NGƯỜI NHẬN CỤ THỂ
        // =========================================================

        /// <summary>
        /// CCCD của người nhận khi RecipientType = individual.
        ///
        /// Không dùng UserId trên giao diện quản trị để tránh
        /// lộ ID nội bộ của người dùng.
        /// </summary>
        [MaxLength(12)]
        public string? CitizenId { get; set; }


        // =========================================================
        // CHỐNG GỬI TRÙNG
        // =========================================================

        /// <summary>
        /// Khóa dùng để chống tạo thông báo trùng.
        ///
        /// Ví dụ:
        /// MAINTENANCE-20260923
        /// EVENT-OPENING-2026
        /// </summary>
        [MaxLength(200)]
        public string? DedupKey { get; set; }
    }
}