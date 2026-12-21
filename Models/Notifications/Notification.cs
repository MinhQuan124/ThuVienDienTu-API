using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ThuVienDienTuApi.Models.Notifications
{
    /// <summary>
    /// Thông báo gửi tới một người dùng cụ thể.
    ///
    /// Một lần gửi thông báo có thể tạo nhiều Notification,
    /// mỗi người nhận tương ứng với một record.
    ///
    /// Các Notification của cùng một lần gửi được liên kết
    /// với nhau bằng BatchId.
    /// </summary>
    public class Notification
    {
        // =========================================================
        // PRIMARY KEY
        // =========================================================

        [Key]
        public string Id { get; set; } = Guid.NewGuid().ToString();


        // =========================================================
        // NHÓM GỬI
        // =========================================================

        /// <summary>
        /// ID của một lần gửi thông báo.
        ///
        /// Ví dụ Admin gửi thông báo cho 1.000 bạn đọc:
        /// 1.000 Notification sẽ có cùng một BatchId.
        ///
        /// Nhờ đó có thể:
        /// - Xem một lần gửi
        /// - Sửa cả nhóm
        /// - Xóa cả nhóm
        /// - Thống kê số người nhận
        /// </summary>
        [Required]
        [MaxLength(100)]
        public string BatchId { get; set; } = Guid.NewGuid().ToString();


        /// <summary>
        /// Đối tượng nhận của lần gửi.
        ///
        /// reader     = Bạn đọc
        /// staff      = Cán bộ thư viện
        /// admin      = Quản trị viên
        /// all        = Bạn đọc + Cán bộ
        /// individual = Người cụ thể
        /// </summary>
        [Required]
        [MaxLength(20)]
        public string RecipientType { get; set; } = "reader";


        // =========================================================
        // USER NHẬN THÔNG BÁO
        // =========================================================

        /// <summary>
        /// ID người nhận thông báo.
        /// </summary>
        [Required]
        [MaxLength(100)]
        public string UserId { get; set; } = null!;


        /// <summary>
        /// Người dùng nhận thông báo.
        /// </summary>
        [ForeignKey(nameof(UserId))]
        public User User { get; set; } = null!;


        // =========================================================
        // LOẠI NOTIFICATION
        // =========================================================

        /// <summary>
        /// Loại notification.
        ///
        /// Ví dụ:
        /// BOOK_RENT_SUCCESS
        /// BOOK_EXPIRING
        /// BOOK_EXPIRED
        /// BOOK_RETURNED
        /// FORUM_REPLY
        /// FORUM_LIKE
        /// FORUM_TOPIC_CREATED
        /// SYSTEM
        /// LIBRARY
        /// EVENT
        /// STAFF
        /// </summary>
        [Required]
        [MaxLength(50)]
        public string Type { get; set; } = "SYSTEM";


        // =========================================================
        // NỘI DUNG
        // =========================================================

        /// <summary>
        /// Tiêu đề hiển thị.
        /// </summary>
        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;


        /// <summary>
        /// Nội dung hiển thị.
        /// </summary>
        [Required]
        [MaxLength(1000)]
        public string Content { get; set; } = string.Empty;


        // =========================================================
        // ĐỐI TƯỢNG LIÊN QUAN
        // =========================================================

        /// <summary>
        /// ID đối tượng liên quan.
        ///
        /// Ví dụ:
        /// - BookId
        /// - TopicId
        /// - PostId
        /// - RentalId
        /// </summary>
        [MaxLength(100)]
        public string? TargetId { get; set; }


        /// <summary>
        /// Link frontend khi người dùng bấm vào thông báo.
        /// </summary>
        [MaxLength(500)]
        public string? Url { get; set; }


        /// <summary>
        /// Metadata mở rộng dạng JSON.
        /// </summary>
        public string? DataJson { get; set; }


        // =========================================================
        // TRẠNG THÁI ĐỌC
        // =========================================================

        /// <summary>
        /// Người dùng đã đọc thông báo hay chưa.
        /// </summary>
        public bool IsRead { get; set; } = false;


        /// <summary>
        /// Thời điểm người dùng đọc thông báo.
        /// Lưu UTC.
        /// </summary>
        public DateTime? ReadAt { get; set; }


        // =========================================================
        // GROUP / DEDUPLICATION
        // =========================================================

        /// <summary>
        /// Group nghiệp vụ của notification.
        ///
        /// Dùng cho các notification phát sinh từ cùng
        /// một đối tượng nghiệp vụ.
        ///
        /// Ví dụ:
        /// nhiều người cùng like một bài viết.
        /// </summary>
        [MaxLength(100)]
        public string? GroupKey { get; set; }


        /// <summary>
        /// Khóa chống tạo notification trùng.
        ///
        /// Thông thường có thể kết hợp:
        /// DedupKey + UserId
        /// </summary>
        [MaxLength(200)]
        public string? DeduplicationKey { get; set; }


        // =========================================================
        // ƯU TIÊN
        // =========================================================

        /// <summary>
        /// Mức độ ưu tiên.
        ///
        /// 0 = Bình thường
        /// 1 = Quan trọng
        /// 2 = Khẩn cấp
        /// </summary>
        [Range(0, 2)]
        public int Priority { get; set; } = 0;


        // =========================================================
        // AUDIT
        // =========================================================

        /// <summary>
        /// Thời điểm tạo notification.
        /// Lưu UTC.
        /// </summary>
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;


        /// <summary>
        /// Thời điểm cập nhật notification.
        /// Lưu UTC.
        /// </summary>
        public DateTime? UpdatedAt { get; set; }


        // =========================================================
        // SOFT DELETE
        // =========================================================

        /// <summary>
        /// Đánh dấu notification đã bị xóa.
        /// Không xóa vật lý khỏi database.
        /// </summary>
        public bool IsDeleted { get; set; } = false;
    }
}