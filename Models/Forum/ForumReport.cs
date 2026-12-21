using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models.Forum
{
    public enum ForumReportStatus
    {
        Pending = 0,
        Reviewed = 1,
        Rejected = 2,
        Resolved = 3
    }

    public class ForumReport
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();

        // ==============================
        // NỘI DUNG BỊ BÁO CÁO
        // ==============================

        [Required]
        public string PostId { get; set; } = string.Empty;

        public ForumPost? Post { get; set; }

        // ==============================
        // NGƯỜI BÁO CÁO
        // ==============================

        [Required]
        public string ReporterUserId { get; set; } = string.Empty;

        public User? ReporterUser { get; set; }

        // ==============================
        // NỘI DUNG BÁO CÁO
        // ==============================

        [Required]
        [MaxLength(100)]
        public string Reason { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Description { get; set; }

        // ==============================
        // XỬ LÝ
        // ==============================

        public ForumReportStatus Status { get; set; }
            = ForumReportStatus.Pending;

        public string? ProcessedBy { get; set; }

        public DateTime? ProcessedAt { get; set; }

        [MaxLength(1000)]
        public string? ProcessNote { get; set; }

        // ==============================
        // THỜI GIAN
        // ==============================

        public DateTime CreatedAt { get; set; }
            = DateTime.UtcNow;
    }
}