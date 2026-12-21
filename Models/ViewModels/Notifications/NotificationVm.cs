namespace ThuVienDienTuApi.Models.ViewModels.Notifications
{
    /// <summary>
    /// ViewModel hiển thị một nhóm thông báo hệ thống
    /// trên trang quản trị.
    /// </summary>
    public class NotificationVm
    {
        // =========================================================
        // NHÓM THÔNG BÁO
        // =========================================================

        /// <summary>
        /// ID của một lần gửi thông báo.
        ///
        /// Tất cả Notification được tạo trong cùng một lần gửi
        /// sẽ có cùng BatchId.
        ///
        /// Dùng để:
        /// - Xem chi tiết
        /// - Chỉnh sửa cả nhóm
        /// - Xóa cả nhóm
        /// </summary>
        public string BatchId { get; set; } = string.Empty;


        // =========================================================
        // ĐỐI TƯỢNG NHẬN
        // =========================================================

        /// <summary>
        /// Đối tượng nhận của nhóm thông báo.
        ///
        /// reader     = Bạn đọc
        /// staff      = Cán bộ thư viện
        /// admin      = Quản trị viên
        /// all        = Bạn đọc + Cán bộ
        /// individual = Người cụ thể
        /// </summary>
        public string RecipientType { get; set; } = "reader";


        /// <summary>
        /// Tên hiển thị của đối tượng nhận.
        ///
        /// Chỉ phục vụ giao diện quản trị,
        /// không dùng để xử lý nghiệp vụ.
        /// </summary>
        public string RecipientTypeText { get; set; } = "Bạn đọc";


        // =========================================================
        // THÔNG TIN THÔNG BÁO
        // =========================================================

        /// <summary>
        /// Loại thông báo.
        ///
        /// Ví dụ:
        /// SYSTEM
        /// MAINTENANCE
        /// LIBRARY
        /// BOOK
        /// EVENT
        /// STAFF
        /// STAFF_TASK
        /// ADMIN
        /// </summary>
        public string Type { get; set; } = "SYSTEM";


        /// <summary>
        /// Tiêu đề thông báo.
        /// </summary>
        public string Title { get; set; } = string.Empty;


        /// <summary>
        /// Nội dung thông báo.
        /// </summary>
        public string Content { get; set; } = string.Empty;


        /// <summary>
        /// Đường dẫn khi người dùng bấm vào thông báo.
        /// </summary>
        public string? Url { get; set; }


        /// <summary>
        /// Mức độ ưu tiên.
        ///
        /// 0 = Bình thường
        /// 1 = Quan trọng
        /// 2 = Khẩn cấp
        /// </summary>
        public int Priority { get; set; }


        // =========================================================
        // THỜI GIAN
        // =========================================================

        /// <summary>
        /// Thời điểm tạo nhóm thông báo.
        /// Database lưu theo UTC.
        /// </summary>
        public DateTime CreatedAt { get; set; }


        // =========================================================
        // THỐNG KÊ
        // =========================================================

        /// <summary>
        /// Tổng số người nhận trong nhóm thông báo.
        /// </summary>
        public int TotalSent { get; set; }
    }
}