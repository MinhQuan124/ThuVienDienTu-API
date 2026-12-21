namespace ThuVienDienTuApi.Models.Notifications
{
    /// <summary>
    /// Các loại thông báo được sử dụng trong toàn hệ thống.
    /// </summary>
    public static class NotificationType
    {
        // =========================================================
        // HỆ THỐNG
        // =========================================================

        /// <summary>
        /// Thông báo chung của hệ thống.
        /// </summary>
        public const string System = "SYSTEM";


        /// <summary>
        /// Thông báo bảo trì hệ thống.
        /// </summary>
        public const string Maintenance = "MAINTENANCE";


        // =========================================================
        // THƯ VIỆN / BẠN ĐỌC
        // =========================================================

        /// <summary>
        /// Thông báo nghiệp vụ thư viện chung.
        /// </summary>
        public const string Library = "LIBRARY";


        /// <summary>
        /// Thông báo sách/tài liệu mới.
        /// </summary>
        public const string Book = "BOOK";


        /// <summary>
        /// Sự kiện của thư viện.
        /// </summary>
        public const string Event = "EVENT";


        // =========================================================
        // MƯỢN / TRẢ / THUÊ SÁCH
        // =========================================================

        public const string BookRentSuccess =
            "BOOK_RENT_SUCCESS";

        public const string BookExpiring =
            "BOOK_EXPIRING";

        public const string BookExpired =
            "BOOK_EXPIRED";

        public const string BookReturned =
            "BOOK_RETURNED";


        // =========================================================
        // DIỄN ĐÀN
        // =========================================================

        public const string ForumReply =
            "FORUM_REPLY";

        public const string ForumLike =
            "FORUM_LIKE";

        public const string ForumTopicCreated =
            "FORUM_TOPIC_CREATED";


        // =========================================================
        // CÁN BỘ
        // =========================================================

        /// <summary>
        /// Thông báo nghiệp vụ dành cho cán bộ thư viện.
        /// </summary>
        public const string Staff =
            "STAFF";


        /// <summary>
        /// Thông báo công việc dành cho cán bộ.
        /// </summary>
        public const string StaffTask =
            "STAFF_TASK";


        // =========================================================
        // QUẢN TRỊ
        // =========================================================

        /// <summary>
        /// Thông báo dành cho Admin.
        /// </summary>
        public const string Admin =
            "ADMIN";
    }
}