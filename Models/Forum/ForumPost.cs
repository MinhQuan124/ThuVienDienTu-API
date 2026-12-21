using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models.Forum
{
    /// <summary>
    /// Trạng thái của bài viết hoặc bình luận trên diễn đàn.
    /// </summary>
    public enum PostStatus
    {
        /// <summary>
        /// Nội dung đang hoạt động và được hiển thị.
        /// </summary>
        Active = 0,

        /// <summary>
        /// Nội dung đã bị ẩn.
        /// </summary>
        Hidden = 1,

        /// <summary>
        /// Nội dung đang bị đánh dấu để kiểm tra.
        /// </summary>
        Flagged = 2,

        /// <summary>
        /// Nội dung đã bị xóa.
        /// </summary>
        Deleted = 3
    }

    /// <summary>
    /// Bài viết hoặc bình luận trong diễn đàn.
    /// </summary>
    public class ForumPost
    {
        // =========================================================
        // THÔNG TIN CƠ BẢN
        // =========================================================

        /// <summary>
        /// Khóa chính.
        /// </summary>
        public string Id { get; set; } = Guid.NewGuid().ToString();

        /// <summary>
        /// Mã chủ đề.
        /// </summary>
        [Required]
        public string TopicId { get; set; } = string.Empty;

        /// <summary>
        /// Chủ đề chứa bài viết/bình luận.
        /// </summary>
        public ForumTopic? Topic { get; set; }

        /// <summary>
        /// Mã người đăng.
        /// </summary>
        [Required]
        public string UserId { get; set; } = string.Empty;

        /// <summary>
        /// Người đăng.
        /// </summary>
        public User? User { get; set; }

        /// <summary>
        /// Nội dung bài viết/bình luận.
        /// </summary>
        [Required]
        public string Content { get; set; } = string.Empty;

        // =========================================================
        // PHÂN LOẠI NỘI DUNG
        // =========================================================

        /// <summary>
        /// True nếu đây là bài viết mở đầu chủ đề.
        /// False nếu đây là bình luận/phản hồi.
        /// </summary>
        public bool IsTopicStarter { get; set; } = false;

        /// <summary>
        /// Đánh dấu nội dung đã bị xóa mềm.
        /// </summary>
        public bool IsDeleted { get; set; } = false;

        /// <summary>
        /// Trạng thái hiện tại của nội dung.
        /// </summary>
        public PostStatus Status { get; set; } = PostStatus.Active;

        // =========================================================
        // TƯƠNG TÁC
        // =========================================================

        /// <summary>
        /// Tổng số lượt thích.
        /// </summary>
        public int LikeCount { get; set; } = 0;

        /// <summary>
        /// Tổng số lượt báo cáo.
        /// </summary>
        public int ReportCount { get; set; } = 0;

        // =========================================================
        // QUAN HỆ BÌNH LUẬN
        // =========================================================

        /// <summary>
        /// Mã bài viết cha.
        /// Null nếu là bài viết mở đầu hoặc phản hồi cấp đầu tiên.
        /// </summary>
        public string? ParentId { get; set; }

        /// <summary>
        /// Bài viết cha.
        /// </summary>
        public ForumPost? Parent { get; set; }

        /// <summary>
        /// Các phản hồi trực tiếp của bài viết này.
        /// </summary>
        public ICollection<ForumPost> Replies { get; set; }
            = new List<ForumPost>();

        // =========================================================
        // PHẢN ỨNG
        // =========================================================

        /// <summary>
        /// Các phản ứng của người dùng đối với bài viết.
        /// </summary>
        public ICollection<ForumPostReaction> Reactions { get; set; }
            = new List<ForumPostReaction>();

        // =========================================================
        // THỜI GIAN
        // =========================================================

        /// <summary>
        /// Thời điểm tạo nội dung.
        /// </summary>
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Thời điểm cập nhật gần nhất.
        /// </summary>
        public DateTime? UpdatedAt { get; set; }
    }
}